# POSNEX API (.NET)

Backend independiente del frontend Angular. La solución está organizada por capas:

- `Posnex.Api`: endpoints REST, autenticación, validación HTTP, CORS, rate limiting y Swagger.
- `Posnex.BLL`: casos de uso y reglas del negocio.
- `Posnex.DAL`: Entity Framework Core, PostgreSQL y repositorios.
- `Posnex.Entities`: entidades y enumeraciones del dominio.

## Requisitos

- .NET SDK 10.
- PostgreSQL y una base de datos destino vacía o revisada para recibir las tablas nuevas.

## Configuración local

Copia el ejemplo a `Posnex.Api/appsettings.Development.json` y coloca ahí los datos de PostgreSQL para tu máquina. Ese archivo está excluido de Git para no publicar la contraseña:

```powershell
Copy-Item Posnex.Api/appsettings.Development.json.example Posnex.Api/appsettings.Development.json
```

Completa el valor `Password` con la contraseña de PostgreSQL de tu entorno. No compartas la contraseña ni la agregues a Git. En producción se debe inyectar la cadena desde el gestor de secretos del entorno, no usar este archivo.

La configuración CORS de desarrollo permite Angular en `http://localhost:4200` y `http://127.0.0.1:4200`. En producción configura `Cors__AllowedOrigins__0` y `AllowedHosts` con los dominios reales.

## Migración inicial

La migración `InitialCreate` agrega tablas de ASP.NET Identity, `businesses` y `business_memberships`. No borra tablas existentes. Revisa el nombre correcto de la base antes de aplicarla:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet tool run dotnet-ef database update --project Posnex.DAL --startup-project Posnex.Api
```

El nombre que aparece bajo `Database=` debe ser el nombre de una base real. En PostgreSQL el servidor registrado en pgAdmin, la base de datos y las tablas son objetos distintos. La migración agrega tablas de Identity, `businesses` y `business_memberships`; no reutiliza una tabla preexistente llamada `posnex`.

## Ejecutar

```powershell
dotnet run --project Posnex.Api
```

En desarrollo, Swagger queda en `http://localhost:5071/swagger`.

## Rutas

La autenticación de ASP.NET Core Identity está bajo `/api/v1/auth` (`/register`, `/login`, `/refresh`). Los endpoints de negocio requieren el token bearer de `/login`.

| Método | Ruta | Acción |
| --- | --- | --- |
| GET | `/api/v1/businesses` | Lista negocios del usuario autenticado |
| POST | `/api/v1/businesses` | Crea negocio de tipo `Ecommerce` o `Restaurant` |
| GET | `/api/v1/businesses/{id}` | Obtiene un negocio propio |
| PUT | `/api/v1/businesses/{id}` | Actualiza nombre, colores y logo |
| DELETE | `/api/v1/businesses/{id}` | Lo marca eliminado, sin borrar físicamente |
| GET | `/api/v1/businesses/{businessId}/catalog?since={cursor}` | Catálogo completo o cambios para caché offline |
| POST | `/api/v1/businesses/{businessId}/sync/orders` | Sincroniza pedidos offline por lotes e idempotencia |
| POST | `/api/v1/businesses/{businessId}/orders/{orderId}/delivery-quotes` | Cotiza una entrega Uber Direct |
| POST | `/api/v1/businesses/{businessId}/orders/{orderId}/deliveries` | Solicita una entrega con una cotización vigente |
| GET | `/api/v1/businesses/{businessId}/orders/{orderId}/deliveries` | Consulta estado, repartidor y enlace de rastreo |
| POST | `/api/v1/webhooks/uber-direct` | Recibe webhooks de entrega firmados por Uber |

La migración `OfflineDeliveryAndSync` ejecuta el SQL de catálogo, sincronización y Uber Direct bajo
`Posnex.DAL/Persistence/Migrations/Scripts/OfflineDeliveryAndSync.sql`. Para una base existente, aplica
las migraciones después de revisar el destino:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet tool run dotnet-ef database update --project Posnex.DAL --startup-project Posnex.Api
```

Configura las credenciales de Uber Direct exclusivamente en secretos del backend o variables de entorno:
`UberDirect__ClientId`, `UberDirect__ClientSecret`, `UberDirect__CustomerId` y
`UberDirect__WebhookSigningKey`. Registra `POST /api/v1/webhooks/uber-direct` como webhook HTTPS en
Uber Direct. La app móvil/web nunca debe recibir el client secret ni la llave de firma.

El webhook acepta `event.delivery_status` y `event.courier_update`, verifica el HMAC-SHA256 del cuerpo
con `x-uber-signature` (también admite `x-postmates-signature`) y deduplica por id de evento.
Los estados de Uber `pending`, `pickup`, `pickup_complete`, `dropoff`, `delivered`, `canceled` y
`returned` se guardan como `requested`, `courier_assigned`, `picked_up`, `delivering`, `delivered`,
`cancelled` y `returned`, respectivamente.

El tipo de negocio queda establecido al crearlo. Cada negocio nuevo se relaciona con el usuario autenticado como `Owner`. Las lecturas y escrituras se filtran por esa membresía, y un negocio eliminado se excluye de las consultas.

Los colores se validan como `#RRGGBB`. `LogoUrl` es opcional y por ahora acepta solo HTTPS. La carga directa de archivos de logo queda para una siguiente etapa.

## Seguridad inicial

- Contraseñas gestionadas y hasheadas por ASP.NET Core Identity. Temporalmente no hay requisitos de longitud ni complejidad; el campo sigue siendo obligatorio y se mantienen los límites de intentos.
- Autenticación bearer, rutas del negocio protegidas y filtradas por el propietario.
- Rate limit en endpoints de autenticación.
- CORS limitado a los orígenes del frontend configurados.
- Manejo uniforme de errores; los detalles internos no se devuelven al cliente.
- Secretos fuera de la configuración versionada.
- En desarrollo las claves de Data Protection se guardan en `Posnex.Api/.data-protection-keys/`, carpeta excluida de Git.

Antes de producción quedan por agregar verificación de email, almacenamiento durable de claves de Data Protection, roles/permisos completos, auditoría durable y políticas de despliegue/backup.

## Prueba de integración de operación

Levanta la API sobre una base PostgreSQL de pruebas con las migraciones aplicadas. Ejecuta el siguiente comando desde la raíz de este repositorio con Node.js 22:

```powershell
$env:POSNEX_TEST_URL = "http://localhost:5071"
node tests/operational-integration.mjs
```

El script crea dos cuentas y cuatro negocios de prueba. Comprueba que ventas, catálogo, movimientos de inventario, menú, meseros, comandas y sincronización quedan asociados al negocio correspondiente. La prueba crea datos en la base configurada por la API.

## Compras

`/api/v1/businesses/{businessId}/purchases` registra la mercancía que llega de un proveedor. Solo el propietario del negocio tiene acceso.

| Método y ruta | Uso |
|---|---|
| `GET /purchases` | Últimas 200 compras |
| `GET /purchases/{id}` | Detalle |
| `POST /purchases` | Registra la compra, suma existencias y actualiza el costo del producto |
| `PUT /purchases/{id}` | Corrige el proveedor o la nota |
| `POST /purchases/{id}/cancel` | Cancela la compra y resta las existencias que sumó |

Una compra no se borra. Para corregir productos o cantidades se cancela y se registra otra. La cancelación se rechaza si las existencias ya se usaron y no restaura el costo anterior.

`clientRequestId` evita duplicados: repetir la misma solicitud devuelve la compra original.

Requiere la migración `AddPurchases`, que solo crea las tablas `purchases` y `purchase_items`. Prueba, con la misma configuración de la sección anterior:

```powershell
node tests/purchases-integration.mjs
```

## Pedidos de clientes

El dueño genera un link y el cliente pide sin cuenta. Requiere la migración `AddCustomerOrders`.

| Método y ruta | Quién | Uso |
|---|---|---|
| `GET`, `POST`, `DELETE /businesses/{id}/order-link` | Dueño | Consulta, genera o apaga el link. Generar otro anula el anterior |
| `GET /public/menus/{code}` | Invitado | Menú sin costos ni existencias exactas |
| `POST /public/menus/{code}/orders` | Invitado | Crea el pedido con los precios del servidor |
| `GET /public/orders/{token}` | Invitado | Estado del pedido; `token` solo lo tiene quien lo hizo |
| `GET /businesses/{id}/customer-orders` | Dueño | Últimos 200 pedidos |
| `POST /businesses/{id}/customer-orders/{orderId}/accept` | Dueño | Acepta y descuenta existencias |
| `POST .../cancel` | Dueño | Rechaza, o cancela y devuelve existencias |
| `POST .../complete` | Dueño | Marca entregado y registra el pago en efectivo |

Las rutas van después de `/api/v1`. Cada IP puede crear 6 pedidos por minuto.

`simulatedDelivery` es una **simulación**: se calcula con la hora en que se aceptó el pedido, no se guarda y nunca llama a Uber Direct.

### Avisos push

Un pedido nuevo avisa a los dueños del negocio. Aceptarlo, cancelarlo o entregarlo avisa al cliente. Los avisos no llevan nombre, teléfono ni dirección.

| Variable | Para qué | Secreta |
|---|---|---|
| `Push__PublicWebUrl` | Dirección `https` de la web, para armar el link | No |
| `Push__FirebaseServiceAccountJson` | Avisos en la app Android | **Sí** |
| `Push__WebPushPublicKey` | Avisos en navegadores | No |
| `Push__WebPushPrivateKey` | Avisos en navegadores | **Sí** |

Sin estas variables los pedidos funcionan igual, pero no se envían avisos. Prueba (tarda un minuto por el límite de pedidos):

```powershell
node tests/customer-orders-integration.mjs
```
