'use strict';

const $ = id => document.getElementById(id);
const formatPrice = value => value.toLocaleString('cs-CZ', { style: 'currency', currency: 'CZK' });

let user = null;
let cart = JSON.parse(localStorage.getItem('cart') ?? '[]');
let coupon = '';

async function api(path, method = 'GET', body) {
  const response = await fetch(`/api/${path}`, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : {},
    body: body ? JSON.stringify(body) : undefined
  });
  const text = await response.text();
  const data = text ? JSON.parse(text) : null;

  if (!response.ok) {
    const fallback = {
      401: 'Nejdřív se přihlaste.',
      403: 'K této akci nemáte oprávnění.',
      404: 'Položka už neexistuje.'
    };
    throw new Error(data?.detail ?? fallback[response.status] ?? 'Požadavek se nepodařilo zpracovat.');
  }
  return data;
}

function element(tag, properties = {}, ...children) {
  const node = Object.assign(document.createElement(tag), properties);
  node.append(...children);
  return node;
}

function showMessage(text, is_error = false) {
  $('message').textContent = text;
  $('message').className = is_error ? 'error' : '';
  $('message').hidden = !text;
}

async function run(action) {
  showMessage('');
  try {
    await action();
  } catch (error) {
    showMessage(error.message, true);
  }
}

const onClick = (id, action) => $(id).addEventListener('click', () => run(action));
const onSubmit = (id, action) => $(id).addEventListener('submit', event => {
  event.preventDefault();
  run(action);
});

const loaders = { shop: loadProducts, cart: renderCart, orders: loadOrders, admin: loadAdmin };

async function show(view) {
  document.querySelectorAll('main > section').forEach(section => section.hidden = section.id !== view);
  document.querySelectorAll('nav [data-view]').forEach(button =>
    button.classList.toggle('active', button.dataset.view === view));
  await loaders[view]?.();
}

function setUser(new_user) {
  user = new_user;
  $('user-name').textContent = user?.userName ?? '';
  $('user-name').hidden = $('logout').hidden = $('nav-orders').hidden = !user;
  $('nav-login').hidden = !!user;
  $('nav-admin').hidden = user?.role !== 'Admin';
}

let last_search = 0;

async function loadProducts() {
  const search = ++last_search;
  const products = await api(`products?search=${encodeURIComponent($('search').value)}`);
  if (search !== last_search) {
    return;
  }
  $('no-products').hidden = products.length > 0;
  $('products').replaceChildren(...products.map(product => {
    const button = element('button', {
      className: 'add-to-cart',
      textContent: product.stock > 0 ? 'Do košíku' : 'Vyprodáno',
      disabled: product.stock === 0,
      onclick: () => run(() => addToCart(product))
    });
    const card = element('article', { className: 'product-card' },
      element('h2', { textContent: product.name }),
      element('p', { textContent: product.description }),
      element('p', { textContent: `Skladem: ${product.stock} ks` }),
      element('p', { className: 'price', textContent: formatPrice(product.price) }),
      button);
    card.dataset.productId = product.id;
    return card;
  }));
}

function saveCart() {
  localStorage.setItem('cart', JSON.stringify(cart));
  $('cart-count').textContent = cart.reduce((sum, item) => sum + item.quantity, 0);
}

function clearCart() {
  cart = [];
  coupon = $('coupon').value = '';
  saveCart();
}

function addToCart(product) {
  const item = cart.find(i => i.productId === product.id);
  if (item) {
    item.quantity++;
  } else {
    cart.push({ productId: product.id, name: product.name, price: product.price, quantity: 1 });
  }
  saveCart();
  showMessage(`${product.name}: přidáno do košíku.`);
}

const cartItems = () => cart.map(item => ({ productId: item.productId, quantity: item.quantity }));

function showPrice(price) {
  for (const key of ['subtotal', 'discount', 'shipping', 'total']) {
    $(key).textContent = price ? formatPrice(price[key]) : '–';
  }
}

async function renderCart() {
  $('cart-empty').hidden = cart.length > 0;
  $('cart-content').hidden = cart.length === 0;
  $('cart-items').replaceChildren(...cart.map(item => {
    const quantity = element('input', {
      type: 'number', min: 1, value: item.quantity, className: 'quantity', ariaLabel: `Počet: ${item.name}`,
      onchange: () => run(() => {
        item.quantity = Math.max(1, Math.trunc(Number(quantity.value)) || 1);
        saveCart();
        return renderCart();
      })
    });
    const remove = element('button', {
      className: 'remove', textContent: 'Odebrat',
      onclick: () => run(() => {
        cart = cart.filter(i => i !== item);
        saveCart();
        return renderCart();
      })
    });
    return element('tr', {},
      element('td', { textContent: item.name }),
      element('td', { textContent: formatPrice(item.price) }),
      element('td', {}, quantity),
      element('td', {}, remove));
  }));

  if (cart.length > 0) {
    showPrice(null);
    showPrice(await api('cart/calculate', 'POST', { items: cartItems(), coupon }));
  }
}

async function applyCoupon() {
  const new_coupon = $('coupon').value.trim();
  showPrice(await api('cart/calculate', 'POST', { items: cartItems(), coupon: new_coupon }));
  coupon = new_coupon;
  if (coupon) {
    showMessage('Slevový kód byl použit.');
  }
}

async function placeOrder() {
  if (!user) {
    await show('login');
    showMessage('Pro dokončení objednávky se přihlaste.', true);
    return;
  }
  const order = await api('orders', 'POST', { items: cartItems(), coupon, address: $('address').value });
  clearCart();
  $('confirmation-number').textContent = order.id;
  $('confirmation-total').textContent = formatPrice(order.total);
  await show('confirmation');
}

async function loadOrders() {
  const orders = await api('orders');
  $('no-orders').hidden = orders.length > 0;
  $('order-list').replaceChildren(...orders.map(order =>
    element('article', { className: 'order' },
      element('h2', { textContent: `Objednávka č. ${order.id}` }),
      element('div', { textContent: `${new Date(order.createdAt).toLocaleString('cs-CZ')}, ${order.address}` }),
      element('ul', {}, ...order.items.map(item =>
        element('li', { textContent: `${item.quantity}× ${item.productName}` }))),
      element('strong', { className: 'order-total', textContent: formatPrice(order.total) }))));
}

async function signIn(kind) {
  setUser(await api(`auth/${kind}`, 'POST', {
    userName: $(`${kind}-name`).value,
    password: $(`${kind}-password`).value
  }));
  $(`${kind}-form`).reset();
  await show(cart.length > 0 ? 'cart' : 'shop');
}

async function signOut() {
  await api('auth/logout', 'POST');
  setUser(null);
  clearCart();
  await show('shop');
}

async function loadAdmin() {
  const products = await api('products');
  $('admin-products').replaceChildren(...products.map(product =>
    element('tr', {},
      element('td', { textContent: product.name }),
      element('td', { textContent: formatPrice(product.price) }),
      element('td', { textContent: product.stock }),
      element('td', {}, element('button', {
        className: 'delete-product', textContent: 'Smazat',
        onclick: () => run(() => deleteProduct(product))
      })))));
}

async function saveProduct() {
  const product = await api('products', 'POST', {
    name: $('product-name').value,
    description: $('product-description').value,
    price: Number($('product-price').value),
    stock: Number($('product-stock').value)
  });
  $('product-form').reset();
  await loadAdmin();
  showMessage(`${product.name}: produkt byl uložen.`);
}

async function deleteProduct(product) {
  if (!confirm(`Opravdu smazat produkt ${product.name}?`)) {
    return;
  }
  await api(`products/${product.id}`, 'DELETE');
  await loadAdmin();
  showMessage(`${product.name}: produkt byl smazán.`);
}

document.querySelectorAll('nav [data-view]').forEach(button =>
  button.addEventListener('click', () => run(() => show(button.dataset.view))));
onSubmit('search-form', loadProducts);
onSubmit('coupon-form', applyCoupon);
onSubmit('order-form', placeOrder);
onSubmit('login-form', () => signIn('login'));
onSubmit('register-form', () => signIn('register'));
onSubmit('product-form', saveProduct);
onClick('logout', signOut);

run(async () => {
  saveCart();
  setUser(await api('auth/me').catch(() => null));
  await show('shop');
});
