import Link from 'next/link';
import { categories, price } from '../../lib/catalogue.mjs';

export function StorefrontHeader() {
  return <header className="store-header">
    <div className="store-container store-header-content">
      <Link href="/" className="store-brand">
        <span aria-hidden="true" className="store-brand-mark">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinejoin="round">
            <path d="M3 20V8l9-5 9 5v12M3 8l9 5 9-5M12 13v7" />
          </svg>
        </span>TryFurniture
      </Link>
      <nav aria-label="Marketplace navigation">
        <Link href="/browse">Shop</Link>
        <Link href="/design">Design a room</Link>
        <Link href="/sell">Sell</Link>
      </nav>
    </div>
  </header>;
}

export function StorefrontFooter() {
  return <footer className="store-footer">
    <div className="store-container">
      <Link href="/">TryFurniture</Link><span>Lagos, Nigeria</span>
    </div>
  </footer>;
}

export function ProductCards({ products }) {
  return <div className="store-products">
    {products.map(item => <Link key={item.id} href={`/products/${item.id}`} className="store-product">
      <div className="store-product-art">
        {item.posterUrl ? <img src={item.posterUrl} alt="" width="930" height="680" loading="lazy" /> :
          item.modelUrl ? <model-viewer src={item.modelUrl} alt={`3D preview of ${item.name}`}
            loading="lazy" interaction-prompt="none" environment-image="neutral" shadow-intensity="0.8" /> :
            <span>View product details</span>}
      </div>
      <div className="store-product-copy">
        <span className="store-meta">{item.seller}{item.demo && ' · Sample'}</span>
        <h3>{item.name}</h3>
        <strong>{price(item.priceKobo)}</strong>
      </div>
    </Link>)}
  </div>;
}

export function StorefrontHome({ products, catalogStatus }) {
  return <>
    <section className="store-hero">
      <div className="store-hero-copy">
        <p className="store-label">Furniture in Lagos</p>
        <h1>Find furniture<br />that fits.</h1>
        <p>Explore pieces from local sellers. See how they fit in your room at real size.</p>
        <Link href="/browse" className="button store-button">Shop furniture <span aria-hidden="true">→</span></Link>
      </div>
      <img src="/storefront/room-wide.webp" width="1440" height="900" alt="A sofa, coffee table and armchair in a living room" fetchPriority="high" />
    </section>
    <section className="store-block">
      <div className="store-section-title"><h2>Shop by category</h2><Link href="/browse">Browse all</Link></div>
      <div className="store-categories">
        {Object.entries(categories).map(([key, name]) => <Link key={key} href={`/browse?category=${key}`}>
          {name}<span aria-hidden="true">→</span>
        </Link>)}
      </div>
    </section>
    <section id="market" className="store-block">
      <div className="store-section-title"><h2>Featured furniture</h2><Link href="/browse">View catalogue</Link></div>
      {products.length ? <ProductCards products={products.slice(0, 4)} /> :
        <p className="store-notice" role="status">
          {catalogStatus === 'loading' ? 'Loading furniture…' :
            catalogStatus === 'error' ? 'The catalogue is temporarily unavailable.' : 'New furniture listings will appear here.'}
        </p>}
    </section>
  </>;
}
