export const categories = {
  sofas: 'Sofas',
  chairs: 'Chairs',
  tables: 'Tables',
  other: 'Other furniture',
};

export function isCategory(value) {
  return typeof value === 'string' && Object.hasOwn(categories, value);
}

const currency = new Intl.NumberFormat('en-NG', {
  style: 'currency', currency: 'NGN', maximumFractionDigits: 2, minimumFractionDigits: 0,
});

export const price = kobo => currency.format(kobo / 100);
export const productId = /^[a-f0-9-]{36}$/i;
