import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

const base = new URL(process.env.POSNEX_TEST_URL ?? 'http://localhost:55071');
assert.ok(['localhost', '127.0.0.1'].includes(base.hostname), 'Use una API local con una base de pruebas.');
const suffix = randomUUID().slice(0, 8);

async function send(method, path, token, body) {
  const response = await fetch(new URL('/api/v1' + path, base), {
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
  await request('POST', '/auth/register', null, credentials);
  return (await request('POST', '/auth/login?useCookies=false', null, credentials)).accessToken;
}

const owner = await account('pedidos');
const other = await account('ajeno');
const store = await request('POST', '/businesses', owner,
  { name: `Cocina ${suffix}`, type: 'Restaurant', primaryColor: '#304D3D', secondaryColor: '#E6C98B' }, 201);
const root = `/businesses/${store.id}`;
const category = await request('POST', `${root}/categories`, owner, { name: 'Tacos' }, 201);
const product = (name, extra) => request('POST', `${root}/products`, owner,
  { categoryId: category.id, name, brand: 'Casa', sku: name, cost: 5, price: 20.5, initialStock: 4, ...extra }, 201);
const taco = await product('Taco');
const agua = await product('Agua', { trackStock: false, initialStock: 0 });
const oculto = await product('Oculto', { isActive: false });
const stock = async () => (await request('GET', `${root}/products/${taco.id}`, owner)).stock;

// Link: nace apagado, solo lo maneja el dueño y al regenerarlo el anterior deja de servir.
assert.equal((await request('GET', `${root}/order-link`, owner)).code, null);
await request('POST', `${root}/order-link`, null, undefined, 401);
await request('POST', `${root}/order-link`, other, undefined, 404);
const first = await request('POST', `${root}/order-link`, owner);
const { code } = await request('POST', `${root}/order-link`, owner);
assert.match(code, /^[a-z2-9]{12}$/);
assert.notEqual(code, first.code);
await request('GET', `/public/menus/${first.code}`, null, undefined, 404);

// Menú público: sin costos, existencias exactas ni productos inactivos.
const menu = await request('GET', `/public/menus/${code}`);
assert.deepEqual(menu.products.map(item => item.name), ['Agua', 'Taco']);
assert.deepEqual(Object.keys(menu.products[0]).sort(), ['brand', 'category', 'id', 'imageUrl', 'maximumQuantity', 'name', 'price']);
assert.equal(menu.products[1].maximumQuantity, 4);
assert.ok(!('id' in menu));

const body = (items, extra = {}) => ({
  clientRequestId: randomUUID(), customerName: '  Cliente de prueba  ', customerPhone: '642 100 0000', note: 'Sin cebolla',
  address: { street: 'Calle Prueba 123', neighborhood: 'Centro', city: 'Navojoa', state: 'Sonora', zipCode: '85800',
    latitude: 27.0709, longitude: -109.4437, references: 'Portón blanco' },
  items, ...extra
});
const place = (value, expected = 201) => request('POST', `/public/menus/${code}/orders`, null, value, expected);

// El precio lo pone el servidor aunque el cliente mande otro, y un reintento no duplica.
const payload = body([{ productId: taco.id, quantity: 3, unitPrice: 0.01 }, { productId: agua.id, quantity: 1 }]);
const placed = await place(payload);
assert.equal(placed.total, 82);
assert.equal(placed.status, 'pending');
assert.equal(placed.simulatedDelivery, null);
assert.ok(!('customerPhone' in placed) && !('customerName' in placed));
assert.equal((await place(payload)).trackingToken, placed.trackingToken);
await place({ ...payload, items: [{ productId: agua.id, quantity: 2 }] }, 400);
assert.equal(await stock(), 4, 'Un pedido pendiente no descuenta existencias.');

// Negocio: solo el dueño ve y mueve sus pedidos.
const orders = `${root}/customer-orders`;
await request('GET', orders, other, undefined, 404);
const [received, ...rest] = await request('GET', orders, owner);
assert.equal(rest.length, 0);
assert.equal(received.customerName, 'Cliente de prueba');
assert.equal(received.address.references, 'Portón blanco');
const act = (id, action, token = owner, expected = 200) => request('POST', `${orders}/${id}/${action}`, token, undefined, expected);
await act(received.id, 'accept', other, 404);
await act(received.id, 'complete', owner, 400);
const accepted = await Promise.all([act(received.id, 'accept'), act(received.id, 'accept')]);
assert.deepEqual(accepted.map(order => order.status), ['confirmed', 'confirmed']);
assert.equal(await stock(), 1, 'Aceptar dos veces descuenta una sola vez.');
const tracked = await request('GET', `/public/orders/${placed.trackingToken}`);
assert.equal(tracked.simulatedDelivery.stage, 'searching');
await request('GET', `/public/orders/${randomUUID()}`, null, undefined, 404);

// Entregar registra el pago; después ya no se puede cancelar.
assert.equal((await act(received.id, 'complete')).status, 'completed');
assert.equal((await act(received.id, 'complete')).status, 'completed');
await act(received.id, 'cancel', owner, 400);
assert.equal((await request('GET', `/public/orders/${placed.trackingToken}`)).simulatedDelivery.stage, 'delivered');

// Avisos: solo se registran servicios de navegadores conocidos y por quien corresponde.
const keys = { p256dh: 'x'.repeat(87), auth: 'y'.repeat(22) };
const push = (path, token, endpoint, expected) => request('POST', path, token, { endpoint, keys }, expected);
for (const endpoint of ['http://fcm.googleapis.com/x', 'https://127.0.0.1/x', 'https://fcm.googleapis.com.evil.test/x', 'https://evilpush.apple.com/x'])
  await push('/push/browsers', owner, endpoint, 400);
await push('/push/browsers', null, 'https://fcm.googleapis.com/fcm/send/a', 401);
await push('/push/browsers', owner, `https://fcm.googleapis.com/fcm/send/${suffix}`, 204);
await push(`/public/orders/${placed.trackingToken}/push`, null, `https://fcm.googleapis.com/fcm/send/${suffix}`, 204);
await push(`/public/orders/${randomUUID()}/push`, null, `https://fcm.googleapis.com/fcm/send/${suffix}`, 404);
await request('POST', '/push/devices', owner, { token: 'token-' + suffix }, 204);
await request('POST', '/push/devices', owner, { token: '' }, 400);
await request('POST', '/push/unregister', owner, { endpoint: 'token-' + suffix }, 204);

// Existencias insuficientes, producto inactivo y límite de 6 pedidos por minuto.
await place(body([{ productId: taco.id, quantity: 2 }]), 400);
await place(body([{ productId: oculto.id, quantity: 1 }]), 400);
console.log('Espera de 60 s por el límite de pedidos por minuto...');
assert.equal((await send('POST', `/public/menus/${code}/orders`, null, body([{ productId: agua.id, quantity: 1 }]))).status, 201);
assert.equal((await send('POST', `/public/menus/${code}/orders`, null, body([{ productId: agua.id, quantity: 1 }]))).status, 429);
await new Promise(resolve => setTimeout(resolve, 61_000));
const invalid = [
  body([{ productId: agua.id, quantity: 1 }], { customerPhone: '123' }),
  body([{ productId: agua.id, quantity: 1 }], { customerName: ' ' }),
  body([]),
  body([{ productId: agua.id, quantity: 21 }])
];
for (const value of invalid) await place(value, 400);

// Cancelar un pedido aceptado devuelve las existencias.
const second = await place(body([{ productId: taco.id, quantity: 1 }]));
const pending = (await request('GET', orders, owner)).find(order => order.status === 'pending' && order.total === second.total && order.items[0].productName === 'Taco');
await act(pending.id, 'accept');
assert.equal(await stock(), 0);
await act(pending.id, 'cancel');
await act(pending.id, 'cancel');
assert.equal(await stock(), 1);
await act(pending.id, 'accept', owner, 400);
assert.equal((await request('GET', `/public/orders/${second.trackingToken}`)).simulatedDelivery, null);

// Apagar el link corta los pedidos nuevos, pero el cliente sigue viendo el suyo.
await request('DELETE', `${root}/order-link`, owner, undefined, 204);
await request('GET', `/public/menus/${code}`, null, undefined, 404);
assert.equal((await request('GET', `/public/orders/${second.trackingToken}`)).status, 'cancelled');
console.log('Pedidos de clientes: todo correcto.');
