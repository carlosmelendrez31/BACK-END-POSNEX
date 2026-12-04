using Microsoft.EntityFrameworkCore.Migrations;

namespace Posnex.DAL.Persistence.Migrations;

public partial class IntegrateOperationalCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            alter table orders drop constraint if exists orders_kind_check;
            alter table orders drop constraint if exists orders_status_check;
            alter table orders add constraint orders_kind_check check (kind in ('sale','delivery','restaurant'));
            alter table orders add constraint orders_status_check check (
              status in ('confirmed','delivering','completed','cancelled','pending','preparing','ready','delivered'));
            update stock_movements set type = case
              when lower(type) = 'initial' then 'Initial'
              when quantity_delta > 0 then 'Entry'
              else 'Exit'
            end
            where type not in ('Initial','Entry','Exit');

            create or replace function fn_assert_member(p_business_id uuid, p_user_id uuid)
            returns void language plpgsql stable as $$
            begin
              if not exists (select 1 from business_memberships m join businesses b on b.id = m.business_id
                             where m.business_id = p_business_id and m.user_id = p_user_id and m.is_active and m.role = 'Owner' and not b.is_deleted) then
                raise exception 'forbidden' using errcode = '42501';
              end if;
            end $$;

            create or replace function fn_sync_order(p_business_id uuid, p_user_id uuid, p_payload jsonb)
            returns jsonb language plpgsql as $$
            declare
              v_req      uuid;
              v_items    jsonb := p_payload->'items';
              v_order_id uuid;
              v_total    numeric(12,2);
              v_missing  integer;
              v_flagged  boolean;
            begin
              perform fn_assert_member(p_business_id, p_user_id);

              v_req := (p_payload->>'client_request_id')::uuid;
              if v_req is null then raise exception 'invalid_payload: client_request_id' using errcode = '22023'; end if;
              if v_items is null or jsonb_typeof(v_items) <> 'array' then
                raise exception 'invalid_payload: items' using errcode = '22023';
              end if;
              if jsonb_array_length(v_items) = 0 then
                raise exception 'invalid_payload: items vacío' using errcode = '22023';
              end if;

              -- reintento ya procesado
              select o.id into v_order_id from orders o
               where o.business_id = p_business_id and o.client_request_id = v_req;
              if found then
                return jsonb_build_object('client_request_id', v_req, 'status', 'duplicate', 'order_id', v_order_id);
              end if;

              -- productos que no existen en este negocio -> rechazo
              select count(*) into v_missing
              from jsonb_to_recordset(v_items) as i(product_id uuid)
              where not exists (select 1 from products p where p.id = i.product_id and p.business_id = p_business_id);
              if v_missing > 0 then
                insert into sync_conflicts (business_id, client_request_id, type, details)
                values (p_business_id, v_req, 'unknown_product', jsonb_build_object('missing_items', v_missing))
                on conflict do nothing;
                return jsonb_build_object('client_request_id', v_req, 'status', 'rejected', 'reason', 'unknown_product');
              end if;

              -- Keep conflict detection and stock changes in the same inventory transaction.
              perform p.id from products p
               where p.business_id = p_business_id
                 and p.id in (select i.product_id from jsonb_to_recordset(v_items) as i(product_id uuid))
               order by p.id for update;

              select coalesce(sum(i.quantity * i.unit_price), 0) into v_total
              from jsonb_to_recordset(v_items) as i(quantity integer, unit_price numeric);

              insert into orders (business_id, client_request_id, created_by, kind, folio, subtotal, total, customer_name,
                                  customer_phone, dropoff_address, origin, captured_at)
              values (p_business_id, v_req, p_user_id, coalesce(p_payload->>'kind', 'sale'),
                      'OFF-' || replace(v_req::text, '-', ''), v_total, v_total,
                      p_payload->>'customer_name', p_payload->>'customer_phone', p_payload->'dropoff_address',
                      coalesce(p_payload->>'origin', 'offline'),
                      coalesce((p_payload->>'captured_at')::timestamptz, now()))
              on conflict (business_id, client_request_id) do nothing
              returning id into v_order_id;

              if v_order_id is null then   -- carrera: otro request lo insertó entre el SELECT y el INSERT
                select o.id into v_order_id from orders o
                 where o.business_id = p_business_id and o.client_request_id = v_req;
                return jsonb_build_object('client_request_id', v_req, 'status', 'duplicate', 'order_id', v_order_id);
              end if;

              insert into order_items (order_id, product_id, product_name, quantity, unit_price, line_total)
              select v_order_id, i.product_id, p.name, i.quantity, i.unit_price, i.quantity * i.unit_price
              from jsonb_to_recordset(v_items) as i(product_id uuid, quantity integer, unit_price numeric)
              join products p on p.id = i.product_id and p.business_id = p_business_id;

              -- detectar conflictos (contra el estado del servidor ANTES de descontar stock)
              with items as (
                select i.product_id, i.quantity, i.unit_price
                from jsonb_to_recordset(v_items) as i(product_id uuid, quantity integer, unit_price numeric)
              ), qty as (
                select product_id, sum(quantity)::integer as q from items group by product_id
              )
              insert into sync_conflicts (business_id, order_id, client_request_id, type, details)
              select p_business_id, v_order_id, v_req, c.type, jsonb_agg(c.detail)
              from (
                select 'price_changed' as type,
                       jsonb_build_object('product_id', p.id, 'client_price', i.unit_price, 'server_price', p.price) as detail
                  from items i join products p on p.id = i.product_id
                 where p.price <> i.unit_price
                union all
                select 'product_unavailable', jsonb_build_object('product_id', p.id)
                  from qty q join products p on p.id = q.product_id
                 where not p.is_active
                union all
                select 'insufficient_stock',
                       jsonb_build_object('product_id', p.id, 'requested', q.q, 'available', p.stock)
                  from qty q join products p on p.id = q.product_id
                 where p.track_stock and p.stock < q.q
              ) c
              group by c.type
              on conflict do nothing;

              -- descontar stock (puede quedar negativo: el conflicto ya quedó registrado)
              with quantities as (
                select i.product_id, sum(i.quantity)::integer as quantity
                from jsonb_to_recordset(v_items) as i(product_id uuid, quantity integer)
                group by i.product_id
              ), updated as (
                update products p
                   set stock = p.stock - q.quantity, updated_at = now()
                  from quantities q
                 where p.id = q.product_id and p.business_id = p_business_id and p.track_stock
                 returning p.id, q.quantity, p.stock
              )
              insert into stock_movements (id, business_id, product_id, user_id, type,
                                           quantity_delta, stock_before, stock_after, note, created_at)
              select gen_random_uuid(), p_business_id, id, p_user_id, 'Exit',
                     -quantity, stock + quantity, stock, 'Venta sincronizada', now()
                from updated;

              v_flagged := exists (select 1 from sync_conflicts where order_id = v_order_id);
              if v_flagged then
                update orders set has_conflict = true where id = v_order_id;
              end if;

              return jsonb_build_object(
                'client_request_id', v_req,
                'status', case when v_flagged then 'conflict' else 'created' end,
                'order_id', v_order_id,
                'conflicts', coalesce((select jsonb_agg(jsonb_build_object('type', type, 'details', details))
                                         from sync_conflicts where order_id = v_order_id), '[]'::jsonb));
            end $$;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(OfflineDeliveryAndSync.ReadSqlResource(
            "Posnex.DAL.Persistence.Migrations.Scripts.OfflineDeliveryAndSync.sql"));
        // Existing restaurant orders require the widened constraints even after rollback.
    }
}
