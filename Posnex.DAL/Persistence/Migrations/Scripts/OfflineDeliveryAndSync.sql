-- ---------- 1. Catálogo (lo que se consulta offline) -----------------
create table if not exists products (
  id          uuid primary key default gen_random_uuid(),
  business_id uuid not null references businesses(id) on delete cascade,
  name        varchar(160) not null,
  sku         varchar(64),
  price       numeric(12,2) not null check (price >= 0),
  track_stock boolean not null default false,
  stock       integer not null default 0,
  is_active   boolean not null default true,
  created_at  timestamptz not null default now(),
  updated_at  timestamptz not null default now()
);
create index if not exists ix_products_business_updated on products (business_id, updated_at);

-- ---------- 2. Ventas / pedidos --------------------------------------
create table if not exists orders (
  id                uuid primary key default gen_random_uuid(),
  business_id       uuid not null references businesses(id) on delete cascade,
  client_request_id uuid not null,                  -- UUID generado en el dispositivo (idempotencia)
  created_by        uuid not null references "AspNetUsers"("Id"),
  kind              varchar(16) not null default 'sale'
                    check (kind in ('sale','delivery')),   -- mostrador / a domicilio
  status            varchar(24) not null default 'confirmed'
                    check (status in ('confirmed','delivering','completed','cancelled')),
  total             numeric(12,2) not null check (total >= 0),
  customer_name     varchar(120),
  customer_phone    varchar(32),
  dropoff_address   jsonb,                          -- {street,city,state,zip,country,lat,lng,notes}
  origin            varchar(16) not null default 'online' check (origin in ('online','offline')),
  has_conflict      boolean not null default false,
  captured_at       timestamptz not null,           -- hora del dispositivo
  synced_at         timestamptz not null default now(),
  created_at        timestamptz not null default now(),
  updated_at        timestamptz not null default now(),
  unique (business_id, client_request_id)           -- <- evita duplicados al reintentar
);
create index if not exists ix_orders_business_created on orders (business_id, created_at desc);

create table if not exists order_items (
  id           uuid primary key default gen_random_uuid(),
  order_id     uuid not null references orders(id) on delete cascade,
  product_id   uuid not null references products(id),
  product_name varchar(160) not null,               -- snapshot
  quantity     integer not null check (quantity > 0),
  unit_price   numeric(12,2) not null check (unit_price >= 0),  -- precio con el que se vendió
  line_total   numeric(12,2) not null
);
create index if not exists ix_order_items_order on order_items (order_id);

-- Conflictos detectados al sincronizar (para revisión)
create table if not exists sync_conflicts (
  id                uuid primary key default gen_random_uuid(),
  business_id       uuid not null references businesses(id) on delete cascade,
  order_id          uuid references orders(id) on delete cascade,
  client_request_id uuid not null,
  type              varchar(32) not null
                    check (type in ('price_changed','insufficient_stock','product_unavailable','unknown_product')),
  details           jsonb not null,
  resolution        varchar(16) not null default 'pending'
                    check (resolution in ('pending','accepted','dismissed')),
  created_at        timestamptz not null default now(),
  resolved_at       timestamptz,
  resolved_by       uuid references "AspNetUsers"("Id"),
  unique (business_id, client_request_id, type)
);

-- ---------- 3. Uber Direct -------------------------------------------
-- (NO se guardan client_id / client_secret / tokens: viven en variables de entorno del backend)
create table if not exists delivery_quotes (
  id                  uuid primary key default gen_random_uuid(),
  business_id         uuid not null references businesses(id) on delete cascade,
  order_id            uuid not null references orders(id) on delete cascade,
  uber_quote_id       varchar(128) not null unique,
  fee_cents           integer not null,
  currency            varchar(3) not null,
  expires_at          timestamptz not null,
  dropoff_eta         timestamptz,
  created_at          timestamptz not null default now()
);

create table if not exists deliveries (
  id               uuid primary key default gen_random_uuid(),
  business_id      uuid not null references businesses(id) on delete cascade,
  order_id         uuid not null references orders(id) on delete cascade,
  quote_id         uuid references delivery_quotes(id),
  uber_delivery_id varchar(128) not null unique,
  status           varchar(24) not null default 'requested'
                   check (status in ('requested','courier_assigned','picked_up','delivering',
                                     'delivered','cancelled','returned','failed')),
  uber_status      varchar(32),
  tracking_url     varchar(2048),
  courier          jsonb,                           -- {name, lat, lng, vehicle...}
  fee_cents        integer,
  currency         varchar(3),
  delivered_at     timestamptz,
  created_at       timestamptz not null default now(),
  updated_at       timestamptz not null default now()
);
-- una sola entrega "viva" por pedido (si se cancela se puede pedir otra)
create unique index if not exists ux_deliveries_order_active
  on deliveries (order_id) where status not in ('cancelled','returned','failed');

create table if not exists delivery_events (
  id               bigint generated always as identity primary key,
  delivery_id      uuid references deliveries(id) on delete cascade,  -- null = llegó antes de guardar la entrega
  uber_delivery_id varchar(128) not null,
  dedupe_key       varchar(200) not null unique,    -- lo arma el backend (delivery_id+status+timestamp)
  uber_status      varchar(32),
  status           varchar(24),
  tracking_url     varchar(2048),
  courier          jsonb,
  occurred_at      timestamptz,
  received_at      timestamptz not null default now(),
  payload          jsonb not null
);
create index if not exists ix_delivery_events_uber on delivery_events (uber_delivery_id) where delivery_id is null;

-- =====================================================================
-- FUNCIONES
-- =====================================================================

-- Autorización común: el usuario debe ser miembro activo del negocio
create or replace function fn_assert_member(p_business_id uuid, p_user_id uuid)
returns void language plpgsql stable as $$
begin
  if not exists (select 1 from business_memberships m
                 where m.business_id = p_business_id and m.user_id = p_user_id and m.is_active) then
    raise exception 'forbidden' using errcode = '42501';
  end if;
end $$;

-- ---------- Catálogo incremental para el caché offline ---------------
-- p_since = null -> catálogo completo. Incluye inactivos para que el cliente los borre/oculte.
-- El cliente guarda max(updated_at) devuelto como cursor de la siguiente sincronización.
create or replace function fn_catalog_changes(p_business_id uuid, p_user_id uuid, p_since timestamptz default null)
returns setof products language plpgsql stable as $$
begin
  perform fn_assert_member(p_business_id, p_user_id);
  return query
    select * from products p
    where p.business_id = p_business_id
      and (p_since is null or p.updated_at > p_since)
    order by p.updated_at;
end $$;

-- ---------- Sincronizar UNA venta/pedido capturado offline -----------
-- Payload:
-- { "client_request_id": uuid, "kind": "sale|delivery", "captured_at": ts,
--   "customer_name": "", "customer_phone": "", "dropoff_address": {...},
--   "items": [ {"product_id": uuid, "quantity": 2, "unit_price": 45.00} ] }
-- Regresa status: created | duplicate | conflict | rejected
-- Política: una venta ya ocurrida NO se rechaza por precio/stock; se acepta y se marca como conflicto.
-- Solo se rechaza si el producto no existe en ese negocio.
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

  select coalesce(sum(i.quantity * i.unit_price), 0) into v_total
  from jsonb_to_recordset(v_items) as i(quantity integer, unit_price numeric);

  insert into orders (business_id, client_request_id, created_by, kind, total, customer_name,
                      customer_phone, dropoff_address, origin, captured_at)
  values (p_business_id, v_req, p_user_id, coalesce(p_payload->>'kind', 'sale'), v_total,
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
  join products p on p.id = i.product_id;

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
  update products p
     set stock = p.stock - s.q, updated_at = now()
    from (select i.product_id, sum(i.quantity)::integer as q
            from jsonb_to_recordset(v_items) as i(product_id uuid, quantity integer)
           group by i.product_id) s
   where p.id = s.product_id and p.track_stock;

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

-- ---------- Sincronizar la cola completa (cada pedido aislado) -------
create or replace function fn_sync_orders(p_business_id uuid, p_user_id uuid, p_orders jsonb)
returns jsonb language plpgsql as $$
declare
  o   jsonb;
  res jsonb := '[]'::jsonb;
begin
  perform fn_assert_member(p_business_id, p_user_id);
  for o in select * from jsonb_array_elements(p_orders) loop
    begin
      res := res || fn_sync_order(p_business_id, p_user_id, o);
    exception when others then
      res := res || jsonb_build_object('client_request_id', o->>'client_request_id',
                                       'status', 'rejected', 'reason', sqlerrm);
    end;
  end loop;
  return res;
end $$;

-- ---------- Mapeo de estados Uber Direct -> estados internos ---------
create or replace function fn_map_uber_status(p_status text)
returns varchar language sql immutable as $$
  select case lower(p_status)
    when 'pending'         then 'requested'
    when 'pickup'          then 'courier_assigned'
    when 'pickup_complete' then 'picked_up'
    when 'dropoff'         then 'delivering'
    when 'delivered'       then 'delivered'
    when 'canceled'        then 'cancelled'
    when 'returned'        then 'returned'
    else null                                   -- desconocido: se registra el evento pero no se cambia estado
  end::varchar
$$;

create or replace function fn_delivery_rank(p_status text)
returns integer language sql immutable as $$
  select case p_status
    when 'requested' then 0 when 'courier_assigned' then 1 when 'picked_up' then 2
    when 'delivering' then 3 when 'delivered' then 4
    else 5 end                                  -- cancelled / returned / failed
$$;

-- Avanza el estado (nunca retrocede; los terminales no cambian) y refleja en orders
create or replace function fn_advance_delivery(
  p_delivery_id uuid, p_uber_status text, p_tracking_url text, p_courier jsonb, p_occurred_at timestamptz)
returns varchar language plpgsql as $$
declare
  v_cur     varchar;
  v_new     varchar := fn_map_uber_status(p_uber_status);
  v_advance boolean;
  v_order   uuid;
begin
  select d.status, d.order_id into v_cur, v_order from deliveries d where d.id = p_delivery_id for update;
  v_advance := v_new is not null
               and fn_delivery_rank(v_cur) < 4              -- delivered/cancelled/returned son terminales
               and fn_delivery_rank(v_new) >= fn_delivery_rank(v_cur);

  update deliveries d set
    status       = case when v_advance then v_new else d.status end,
    uber_status  = case when v_advance then p_uber_status else d.uber_status end,
    tracking_url = coalesce(p_tracking_url, d.tracking_url),
    courier      = coalesce(p_courier, d.courier),
    delivered_at = case when v_advance and v_new = 'delivered' then coalesce(p_occurred_at, now()) else d.delivered_at end,
    updated_at   = now()
  where d.id = p_delivery_id;

  if v_advance then
    update orders set updated_at = now(),
      status = case when v_new = 'delivered' then 'completed'
                    when v_new in ('courier_assigned','picked_up','delivering') then 'delivering'
                    else status end   -- cancelled/returned: decisión manual, el pedido no se cancela solo
    where id = v_order;
  end if;
  return case when v_advance then v_new else v_cur end;
end $$;

-- ---------- Guardar la entrega creada en Uber (+ reproducir eventos huérfanos)
create or replace function fn_save_delivery(
  p_business_id uuid, p_user_id uuid, p_order_id uuid, p_quote_id uuid,
  p_uber_delivery_id text, p_uber_status text, p_tracking_url text, p_fee_cents integer, p_currency text)
returns uuid language plpgsql as $$
declare
  v_id uuid;
  e    record;
begin
  perform fn_assert_member(p_business_id, p_user_id);
  if not exists (select 1 from orders where id = p_order_id and business_id = p_business_id) then
    raise exception 'order_not_found' using errcode = 'P0002';
  end if;

  insert into deliveries (business_id, order_id, quote_id, uber_delivery_id, status, uber_status,
                          tracking_url, fee_cents, currency)
  values (p_business_id, p_order_id, p_quote_id, p_uber_delivery_id,
          coalesce(fn_map_uber_status(p_uber_status), 'requested'), p_uber_status,
          p_tracking_url, p_fee_cents, p_currency)
  on conflict (uber_delivery_id) do update set updated_at = now()   -- reintento del backend
  returning id into v_id;

  update orders set kind = 'delivery', updated_at = now() where id = p_order_id and kind <> 'delivery';

  -- webhooks que llegaron antes de que guardáramos la entrega
  for e in select ev.id, ev.uber_status, ev.tracking_url, ev.courier, ev.occurred_at
             from delivery_events ev
            where ev.uber_delivery_id = p_uber_delivery_id and ev.delivery_id is null
            order by ev.occurred_at nulls first, ev.id loop
    update delivery_events set delivery_id = v_id, status = fn_map_uber_status(e.uber_status) where id = e.id;
    perform fn_advance_delivery(v_id, e.uber_status, e.tracking_url, e.courier, e.occurred_at);
  end loop;
  return v_id;
end $$;

-- ---------- Webhook de Uber: registrar + aplicar (idempotente) -------
-- Regresa result: applied | duplicate | orphan
create or replace function fn_apply_delivery_event(
  p_uber_delivery_id text, p_dedupe_key text, p_uber_status text, p_occurred_at timestamptz,
  p_tracking_url text, p_courier jsonb, p_payload jsonb)
returns jsonb language plpgsql as $$
declare
  v_delivery uuid;
  v_event    bigint;
  v_status   varchar;
begin
  select d.id into v_delivery from deliveries d where d.uber_delivery_id = p_uber_delivery_id;

  insert into delivery_events (delivery_id, uber_delivery_id, dedupe_key, uber_status, status,
                               tracking_url, courier, occurred_at, payload)
  values (v_delivery, p_uber_delivery_id, p_dedupe_key, p_uber_status, fn_map_uber_status(p_uber_status),
          p_tracking_url, p_courier, p_occurred_at, p_payload)
  on conflict (dedupe_key) do nothing
  returning id into v_event;

  if v_event is null then return jsonb_build_object('result', 'duplicate'); end if;
  if v_delivery is null then return jsonb_build_object('result', 'orphan'); end if;

  v_status := fn_advance_delivery(v_delivery, p_uber_status, p_tracking_url, p_courier, p_occurred_at);
  return jsonb_build_object('result', 'applied', 'delivery_id', v_delivery, 'status', v_status);
end $$;