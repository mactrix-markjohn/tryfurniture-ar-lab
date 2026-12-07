import Link from 'next/link';
import { categories, isCategory } from '../../lib/catalogue.mjs';
import { findListings, product } from '../../lib/store.mjs';
import { ProductCards, StorefrontFooter, StorefrontHeader } from '../components/storefront';

export const dynamic = 'force-dynamic';
export const metadata = { title: 'Browse furniture | TryFurniture' };

const limits = [
  { key: 'width', label: 'Width', max: 2000, field: 'widthCm' },
  { key: 'depth', label: 'Depth', max: 2000, field: 'depthCm' },
  { key: 'height', label: 'Height', max: 2000, field: 'heightCm' },
  { key: 'price', label: 'Price (₦)', max: 100000000, field: 'priceKobo', factor: 100 },
];

function parseFilters(params) {
  const search = typeof params.q === 'string' ? params.q.trim().slice(0, 120) : '';
  const category = isCategory(params.category) ? params.category : '';
  const sort = ['price-low', 'price-high'].includes(params.sort) ? params.sort : '';
  const maximums = Object.fromEntries(limits.map(({ key, max }) => {
    const number = typeof params[key] === 'string' ? Number(params[key]) : NaN;
    return [key, number > 0 && number <= max ? number : null];
  }));
  return { search, category, sort, maximums };
}

export default async function Browse({ searchParams }) {
  const { search, category, sort, maximums } = parseFilters(await searchParams);
  const query = search.toLowerCase();
  const filtered = Boolean(query || category || Object.values(maximums).some(value => value !== null));
  const products = (await findListings('published')).map(product).filter(item =>
    (!category || item.category === category) &&
    (!query || [item.name, item.seller, item.description].some(value => value?.toLowerCase().includes(query))) &&
    limits.every(({ key, field, factor = 1 }) => maximums[key] === null || item[field] <= maximums[key] * factor)
  );
  if (sort) products.sort((a, b) => (a.priceKobo - b.priceKobo) * (sort === 'price-low' ? 1 : -1));

  return <>
    <StorefrontHeader />
    <main className="store-container store-page">
      <div className="store-page-heading">
        <h1>Browse furniture</h1>
        <p>Find pieces by category, price and how much space you have.</p>
      </div>
      <div className="store-browse">
        <form id="browse-filters" action="/browse" method="get" className="store-panel store-filters">
          <div className="store-section-title"><h2>Filters</h2><Link href="/browse">Reset</Link></div>
          <label>Search furniture<input name="q" type="search" maxLength={120} defaultValue={search} placeholder="Name, seller or material" /></label>
          <label>Category<select name="category" defaultValue={category}>
            <option value="">All furniture</option>
            {Object.entries(categories).map(([key, name]) => <option key={key} value={key}>{name}</option>)}
          </select></label>
          <fieldset>
            <legend>Maximum dimensions (cm)</legend>
            {limits.slice(0, 3).map(({ key, label, max }) =>
              <label key={key}>{label}<input name={key} type="number" min="0.1" max={max} step="any" inputMode="decimal" defaultValue={maximums[key] ?? ''} /></label>)}
          </fieldset>
          <label>Maximum price (₦)<input name="price" type="number" min="0.01" max="100000000" step="any" inputMode="decimal" defaultValue={maximums.price ?? ''} /></label>
          <label>Sort<select name="sort" defaultValue={sort}>
            <option value="">Recently published</option>
            <option value="price-low">Price low to high</option>
            <option value="price-high">Price high to low</option>
          </select></label>
          <button type="submit">Apply filters</button>
        </form>
        <section aria-label="Catalogue results" className="store-results">
          {products.length ? <>
            <div className="store-section-title">
              <h2>{products.length} {products.length === 1 ? 'piece' : 'pieces'}</h2>
              <a className="store-mobile-filters" href="#browse-filters">Filters</a>
            </div>
            <ProductCards products={products} />
          </> : <div className="store-panel">
            <h2>{filtered ? 'No furniture matches' : 'No furniture listed yet'}</h2>
            <p>{filtered ? 'Try a larger maximum size or change the category.' : 'Published listings will appear here.'}</p>
            {filtered && <div className="actions">
              <Link href="/browse" className="button">Clear filters</Link>
              <a className="store-mobile-filters" href="#browse-filters">Edit filters</a>
            </div>}
          </div>}
        </section>
      </div>
    </main>
    <StorefrontFooter />
  </>;
}
