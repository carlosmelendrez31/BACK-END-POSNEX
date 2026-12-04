import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

const base = new URL(process.env.POSNEX_TEST_URL ?? 'http://localhost:55071');
assert.ok(['localhost', '127.0.0.1'].includes(base.hostname), 'Use una API local con una base de pruebas.');
const suffix = randomUUID().slice(0, 8);

async function send(method, path, token, body) {
  const response = await fetch(new URL(path, base), {
    method,
    headers: { ...(token && { Authorization: 'Bearer ' + token }), ...(body && { 'Content-Type': 'application/json' }) },
    body: body && JSON.stringify(body)
  });
  const text = await response.text();
  return { status: response.status, data: text ? JSON.parse(text) : null };
}

async function request(method, path, token, body, expected = 200) {
  const result = await send(method, path, token, body);
  assert.equal(result.status, expected, `${method} ${path} -> ${result.status} ${path.includes('/auth/') ? '' : JSON.stringify(result.data)}`);
  return result.data;
}

async function account(prefix) {
  const credentials = { email: `${prefix}-${suffix}@posnex.test`, password: randomUUID() + 'aA!' };
  await request('POST', '/api/v1/auth/register', null, credentials);
  return (await request('POST', '/api/v1/auth/login?useCookies=false', null, credentials)).accessToken;
}

const owner = await account('compras');
const other = await account('ajeno');
const create = (name, token = owner) => request('POST', '/api/v1/businesses', token,
  { name: `${name} ${suffix}`, type: 'Ecommerce', primaryColor: '#304D3D', secondaryColor: '#E6C98B' }, 201);
const store = await create('Tienda');
const second = await create('Otra tienda');
const root = `/api/v1/businesses/${store.id}`;
const purchases = `${root}/purchases`;

async function product(business, sku, extra = {}) {
  const path = `/api/v1/businesses/${business.id}`;
  const existing = await request('GET', `${path}/categories`, owner);
  const category = existing[0] ?? await request('POST', `${path}/categories`, owner, { name: 'General' }, 201);
  return request('POST', `${path}/products`, owner, {
    categoryId: category.id, name: `Producto ${sku}`, brand: 'Prueba', sku, cost: 5, price: 20, initialStock: 2, ...extra
  }, 201);
}
const read = item => request('GET', `${root}/products/${item.id}`, owner);
const movements = item => request('GET', `${root}/products/${item.id}/stock-movements`, owner);

const a = await product(store, 'A');
const b = await product(store, 'B');
const service = await product(store, 'S', { trackStock: false, initialStock: 0 });
const foreign = await product(second, 'X');

const body = {
  clientRequestId: randomUUID(), supplierName: '  Distribuidora Norte  ', note: 'Factura 10',
  items: [{ productId: a.id, quantity: 10, unitCost: 7.35 }, { productId: b.id, quantity: 3, unitCost: 0.1 },
    { productId: service.id, quantity: 1, unitCost: 50 }]
};
const saved = await request('POST', purchases, owner, body, 201);
assert.equal(saved.total, 123.8);
assert.equal(saved.supplierName, 'Distribuidora Norte');
assert.equal(saved.status, 'Received');
assert.equal((await read(a)).stock, 12);
assert.equal((await read(a)).cost, 7.35);
assert.equal((await read(b)).stock, 5);
assert.equal((await read(service)).stock, 0);
assert.equal((await movements(a))[0].note, `Compra ${saved.folio}`);
console.log('OK registra la compra, suma existencias y actualiza el costo');

assert.equal((await request('POST', purchases, owner, body, 201)).id, saved.id);
await request('POST', purchases, owner, { ...body, items: [{ ...body.items[0], quantity: 11 }] }, 400);
const twin = { ...body, clientRequestId: randomUUID(), items: [{ productId: b.id, quantity: 1, unitCost: 1 }] };
const repeated = await Promise.all(Array.from({ length: 6 }, () => request('POST', purchases, owner, twin, 201)));
assert.equal(new Set(repeated.map(item => item.id)).size, 1);
assert.equal((await read(a)).stock, 12);
assert.equal((await read(b)).stock, 6);
await Promise.all(Array.from({ length: 8 }, () => request('POST', purchases, owner,
  { ...twin, clientRequestId: randomUUID() }, 201)));
assert.equal((await read(b)).stock, 14);
console.log('OK los reintentos no duplican y las compras simultáneas no pierden existencias');

const invalid = [
  { ...body, supplierName: ' ' }, { ...body, supplierName: 'x'.repeat(121) }, { ...body, note: 'x'.repeat(251) },
  { ...body, items: [] }, { ...body, items: [null] }, { ...body, items: [body.items[0], body.items[0]] },
  { ...body, items: [{ productId: a.id, quantity: 0, unitCost: 1 }] },
  { ...body, items: [{ productId: a.id, quantity: 1, unitCost: -1 }] },
  { ...body, items: [{ productId: a.id, quantity: 1, unitCost: 1.001 }] },
  { ...body, items: [{ productId: a.id, quantity: 1000000, unitCost: 9999999999 }] },
  { ...body, items: [body.items[0], { productId: foreign.id, quantity: 1, unitCost: 1 }] },
  { ...body, clientRequestId: null }
];
for (const value of invalid)
  await request('POST', purchases, owner, { clientRequestId: randomUUID(), ...value, ...(value.clientRequestId === null ? {} : { clientRequestId: randomUUID() }) }, 400);
assert.equal((await read(a)).stock, 12);
console.log('OK rechaza datos inválidos y productos de otro negocio sin guardar nada');

const edited = await request('PUT', `${purchases}/${saved.id}`, owner, { supplierName: 'Distribuidora Sur', note: ' ' });
assert.equal(edited.supplierName, 'Distribuidora Sur');
assert.equal(edited.note, null);
assert.equal(edited.items.length, 3);
assert.equal((await request('GET', `${purchases}/${saved.id}`, owner)).supplierName, 'Distribuidora Sur');
assert.equal((await request('GET', purchases, owner)).length, 10);
console.log('OK consulta y edita proveedor y nota');

const path = `${purchases}/${saved.id}`;
for (const [method, url, data] of [['GET', purchases], ['POST', purchases, { ...body, clientRequestId: randomUUID() }], ['GET', path],
  ['PUT', path, { supplierName: 'Intruso' }], ['POST', `${path}/cancel`]]) {
  await request(method, url, other, data, 404);
  await request(method, url, null, data, 401);
}
await request('GET', `/api/v1/businesses/${second.id}/purchases/${saved.id}`, owner, null, 404);
await request('POST', `/api/v1/businesses/${second.id}/purchases/${saved.id}/cancel`, owner, null, 404);
console.log('OK otra cuenta u otro negocio no puede ver ni cambiar la compra');

await request('POST', `${root}/products/${a.id}/stock-movements`, owner, { type: 'Exit', quantity: 5 }, 201);
const blocked = await request('POST', `${path}/cancel`, owner, null, 400);
assert.match(blocked.detail, /ya se usaron existencias/);
assert.equal((await read(b)).stock, 14);
await request('POST', `${root}/products/${a.id}/stock-movements`, owner, { type: 'Entry', quantity: 5 }, 201);
const cancelled = await Promise.all(Array.from({ length: 4 }, () => request('POST', `${path}/cancel`, owner)));
assert.ok(cancelled.every(item => item.status === 'Cancelled'));
assert.equal((await read(a)).stock, 2);
assert.equal((await read(b)).stock, 11);
assert.equal((await read(service)).stock, 0);
await request('PUT', path, owner, { supplierName: 'Tarde' }, 400);
console.log('OK cancela una sola vez y no deja existencias negativas');
