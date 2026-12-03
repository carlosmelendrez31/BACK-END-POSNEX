START TRANSACTION;
CREATE TABLE order_payments (
    id uuid NOT NULL,
    order_id uuid NOT NULL,
    method character varying(16) NOT NULL,
    amount numeric(12,2) NOT NULL,
    reference text,
    created_at timestamp with time zone NOT NULL,
    CONSTRAINT "PK_order_payments" PRIMARY KEY (id),
    CONSTRAINT "FK_order_payments_orders_order_id" FOREIGN KEY (order_id) REFERENCES orders (id) ON DELETE CASCADE
);

CREATE INDEX "IX_order_payments_order_id" ON order_payments (order_id);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261202193903_AddOrderPayments', '10.0.0');

COMMIT;

