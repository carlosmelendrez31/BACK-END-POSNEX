
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

const base = new URL(process.env.POSNEX_TEST_URL ?? 'http://localhost:55071');
assert.ok(['localhost', '127.0.0.1'].includes(base.hostname), 'Use una API local con una base de pruebas.');
const suffix = randomUUID().slice(0, 8);

async function request(method, path, token, body, expected = 200) {
  const response = await fetch(new URL(path, base), {
    method,
    headers: {
      ...(token && { Authorization: 'Bearer ' + token }),
      ...(body && { 'Content-Type': 'application/json' })
    },
    body: body && JSON.stringify(body)
  });
  const payload = await response.text();
  const statuses = Array.isArray(expected) ? expected : [expected];
  assert.ok(statuses.includes(response.status), method + ' ' + path + ' -> ' + response.status + ' ' +
    (path.includes('/auth/') ? '' : payload.slice(0, 800)));
  return payload ? JSON.parse(payload) : null;
}

async function account(prefix) {
  const credentials = { email: prefix + '-' + suffix + '@posnex.test', password: randomUUID() + 'aA!' };
  await request('POST', '/api/v1/auth/register', null, credentials);
  const session = await request('POST', '/api/v1/auth/login?useCookies=false', null, credentials);
  assert.ok(session.accessToken);
  return session.accessToken;
}

const businesses = '/api/v1/businesses';
const path = (business, resource) => businesses + '/' + business.id + '/' + resource;
const get = (b, r, t = owner, expected = 200) => request('GET', path(b, r), t, null, expected);
const post = (b, r, body, expected = 201, t = owner) => request('POST', path(b, r), t, body, expected);

await request('GET', '/health/ready');
await request('GET', businesses, null, null, 401);
const owner = await account('owner');
const other = await account('other');

async function business(name, type) {
  return request('POST', businesses, owner, {
    name: name + ' ' + suffix, type, primaryColor: '#304D3D', secondaryColor: '#E6C98B'
  }, 201);
}

const a = await business('Tienda A', 'Ecommerce');
const b = await business('Tienda B', 'Ecommerce');
const restaurant = await business('Restaurante', 'Restaurant');
const secondRestaurant = await business('Restaurante B', 'Restaurant');
assert.deepEqual(new Set((await request('GET', businesses, owner)).map(x => x.id)),
  new Set([a.id, b.id, restaurant.id, secondRestaurant.id]));
assert.deepEqual(await request('GET', businesses, other), []);
console.log('OK cuenta y selector de negocios');

const categories = 'categories';
const products = 'products';
const categoryA = await post(a, categories, { name: 'General' });
const categoryB = await post(b, categories, { name: 'General' });
const menuCategory = await post(restaurant, categories, { name: 'Comida' });
const data = { name: 'Producto único A', brand: 'POSNEX', sku: 'MISMO-SKU', barcode: 'MISMO-CODIGO',
  cost: 10, price: 25, minStock: 2, initialStock: 10, categoryId: categoryA.id };
const productA = await post(a, products, data);
const productB = await post(b, products, { ...data, name: 'Producto único B', categoryId: categoryB.id });
assert.equal(productA.stock, 10);
assert.equal(productA.trackStock, true);
assert.deepEqual((await get(a, products)).map(x => x.id), [productA.id]);
assert.deepEqual((await get(b, products)).map(x => x.id), [productB.id]);
assert.deepEqual((await get(b, categories)).map(x => x.id), [categoryB.id]);
await get(b, products + '/' + productA.id, owner, 404);
await post(b, products, { ...data, sku: 'Otro' }, 400);
await get(a, products, other, 404);
await get(a, categories, other, 404);
console.log('OK categorías, productos, SKU y accesos por negocio');

const moves = product => 'products/' + product.id + '/stock-movements';
const movement = { type: 'Entry', quantity: 3, clientRequestId: randomUUID() };
const entry = await post(a, moves(productA), movement, [200, 201]);
assert.equal(entry.stockAfter, 13);
assert.equal((await post(a, moves(productA), movement, [200, 201])).id, entry.id);
await post(b, moves(productA), movement, 404);
await get(a, moves(productA), other, 404);

const sale = {
  clientRequestId: randomUUID(), discount: 0, items: [{ productId: productA.id, quantity: 2 }],
  payments: [{ method: 'cash', amount: 50 }]
};
const sold = await post(a, 'sales', sale, 200);
assert.equal(sold.total, 50);
assert.equal(sold.status, 'completed');
assert.equal((await post(a, 'sales', sale, 200)).id, sold.id);
// The online response could be lost after the server charged the sale.
const uncertain = { clientRequestId: sale.clientRequestId, kind: 'sale',
  cashPayment: { amount: 50, discount: 0 },
  items: [{ productId: productA.id, quantity: 2, unitPrice: 25 }] };
assert.equal((await post(a, 'sync/orders', { orders: [uncertain] }, 200))[0].status, 'duplicate');
assert.deepEqual((await get(a, 'sales'))[0].payments, [{ method: 'cash', amount: 50, reference: null }]);
assert.deepEqual(await get(b, 'sales'), []);
await get(a, 'sales', other, [400, 403, 404]);
await post(b, 'sales', { ...sale, clientRequestId: randomUUID() }, 400);
assert.equal((await get(a, products + '/' + productA.id)).stock, 11);
assert.equal((await get(b, products + '/' + productB.id)).stock, 10);
assert.ok((await get(a, moves(productA))).some(x => x.type === 'Exit' && x.stockAfter === 11));
console.log('OK venta, pago, reintento y movimiento aislados por negocio');

const food = await post(restaurant, products, { ...data, name: 'Comida', categoryId: menuCategory.id,
  stock: 5, minimumStock: 1, trackStock: true, isActive: true });
const waiter = await post(restaurant, 'restaurant/waiters', { name: 'Mesero A' }, [200, 201]);
const waiterB = await post(secondRestaurant, 'restaurant/waiters', { name: 'Mesero B' }, [200, 201]);
assert.deepEqual((await get(restaurant, 'restaurant/menu')).map(x => x.id), [food.id]);
assert.deepEqual(await get(secondRestaurant, 'restaurant/menu'), []);
assert.deepEqual((await get(secondRestaurant, 'restaurant/waiters')).map(x => x.id), [waiterB.id]);
await get(restaurant, 'restaurant/waiters', other, [400, 403, 404]);
const orderData = { clientRequestId: randomUUID(), waiterId: waiter.id,
  tableName: 'Mesa 1', discount: 0, items: [{ productId: food.id, quantity: 1 }] };
await post(restaurant, 'restaurant/orders', { ...orderData, waiterId: waiterB.id }, 400);
const order = await post(restaurant, 'restaurant/orders', orderData, 200);
assert.equal(order.status, 'pending');
assert.deepEqual(await get(secondRestaurant, 'restaurant/orders'), []);
for (const status of ['preparing', 'ready', 'delivered']) {
  const updated = await request('PATCH', path(restaurant, 'restaurant/orders/' + order.id + '/status'), owner, { status });
  assert.equal(updated.status, status);
}
const paid = await post(restaurant, 'restaurant/orders/' + order.id + '/checkout', {
  payments: [{ method: 'cash', amount: 25 }]
}, 200);
assert.equal(paid.status, 'completed');
const cancelled = await post(restaurant, 'restaurant/orders', { ...orderData, clientRequestId: randomUUID() }, 200);
await request('PATCH', path(restaurant, 'restaurant/orders/' + cancelled.id + '/status'), owner, { status: 'cancelled' });
assert.equal((await get(restaurant, products + '/' + food.id)).stock, 4);
console.log('OK menú, meseros, comandas, estados, cobro y devolución de inventario');

const catalog = await get(a, 'catalog');
assert.deepEqual(catalog.items.map(x => x.id), [productA.id]);
await get(a, 'catalog', other, 404);
const offline = { clientRequestId: randomUUID(), kind: 'sale', capturedAt: new Date().toISOString(),
  cashPayment: { amount: 20, discount: 5 },
  items: [{ productId: productA.id, quantity: 1, unitPrice: 25 }] };
const [synced] = await post(a, 'sync/orders', { orders: [offline] }, 200);
assert.equal(synced.status, 'created', JSON.stringify(synced));
assert.equal((await post(a, 'sync/orders', { orders: [offline] }, 200))[0].status, 'duplicate');
const [rejected] = await post(b, 'sync/orders', { orders: [offline] }, 200);
assert.equal(rejected.status, 'rejected');
await post(a, 'sync/orders', { orders: [offline] }, 404, other);
assert.equal((await get(a, products + '/' + productA.id)).stock, 10);
const sales = await get(a, 'sales');
assert.equal(sales.length, 2);
const cashSale = sales.find(x => x.clientRequestId === offline.clientRequestId);
assert.equal(cashSale.status, 'completed');
assert.equal(cashSale.origin, 'offline');
assert.equal(cashSale.discount, 5);
assert.equal(cashSale.total, 20);
assert.deepEqual(cashSale.payments, [{ method: 'cash', amount: 20, reference: null }]);
assert.equal((await get(a, moves(productA))).length, 4);

const invalid = { ...offline, clientRequestId: randomUUID(), cashPayment: { amount: 5, discount: 0 } };
assert.equal((await post(a, 'sync/orders', { orders: [invalid] }, 200))[0].status, 'rejected');
const stale = { ...offline, clientRequestId: randomUUID(), cashPayment: { amount: 24, discount: 0 },
  items: [{ productId: productA.id, quantity: 1, unitPrice: 24 }] };
assert.equal((await post(a, 'sync/orders', { orders: [stale] }, 200))[0].status, 'conflict');
assert.equal((await post(a, 'sync/orders', { orders: [stale] }, 200))[0].status, 'conflict');
const flagged = (await get(a, 'sales')).find(x => x.clientRequestId === stale.clientRequestId);
assert.equal(flagged.hasConflict, true);
assert.deepEqual(flagged.payments, [{ method: 'cash', amount: 24, reference: null }]);
assert.equal((await get(a, products + '/' + productA.id)).stock, 9);
console.log('OK efectivo, descuento y conflictos preservados sin duplicar pagos');
assert.deepEqual(await get(b, 'sales'), []);
console.log('OK catálogo offline, sincronización, reintento y rechazo entre negocios');

await request('DELETE', businesses + '/' + a.id, owner, null, 204);
await get(a, 'catalog', owner, 404);
await get(a, products, owner, 404);
await post(a, 'sync/orders', { orders: [offline] }, 404);
console.log('OK negocio eliminado bloqueado en catálogo y sincronización');
