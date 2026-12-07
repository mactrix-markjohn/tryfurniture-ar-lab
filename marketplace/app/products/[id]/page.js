import Link from 'next/link';
import { notFound } from 'next/navigation';
import { categories, price, productId } from '../../../lib/catalogue.mjs';
import { getListing, product } from '../../../lib/store.mjs';
import { StorefrontFooter, StorefrontHeader } from '../../components/storefront';

export const dynamic = 'force-dynamic';

export default async function ProductPage({ params }) {
  const { id } = await params;
  if (!productId.test(id)) notFound();
  const row = await getListing(id);
  if (row?.status !== 'published') notFound();
  const item = product(row);

  return <>
    <StorefrontHeader />
    <main className="store-container store-page">
      <nav className="store-breadcrumb" aria-label="Breadcrumb">
        <Link href="/browse">Shop</Link>
        {item.category && <Link href={`/browse?category=${item.category}`}>{categories[item.category]}</Link>}
      </nav>
      <div className="store-detail">
        {item.modelUrl ? <div className="store-viewer">
          <model-viewer src={item.modelUrl} poster={item.posterUrl ?? undefined} alt={`3D model of ${item.name}`}
            camera-controls touch-action="pan-y" shadow-intensity="0.85"
            ar={item.arReady ? '' : undefined} ar-modes="webxr scene-viewer quick-look"
            ar-scale="fixed" ar-placement="floor">
            <button className="room-ar" slot="ar-button">View in my room</button>
          </model-viewer>
          <p>{item.arReady ? 'Drag to rotate. On a supported phone, tap View in my room to preview it at real size.' : 'Drag to rotate the 3D preview.'}</p>
        </div> : <p className="store-notice">A 3D model is unavailable for this listing.</p>}
        <section className="store-detail-copy">
          <p className="store-label">{item.seller}</p>
          <h1>{item.name}</h1>
          <strong className="store-price">{price(item.priceKobo)}</strong>
          {item.description && <p>{item.description}</p>}
          <div className="store-panel">
            <h2>Actual dimensions</h2>
            <dl className="store-dimensions">
              {[['Width', item.widthCm], ['Depth', item.depthCm], ['Height', item.heightCm]].map(([label, number]) =>
                <div key={label}><dt>{label}</dt><dd>{number} cm</dd></div>)}
            </dl>
            {item.modelUrl && <p className="store-meta">{item.demo ? 'Sample furniture model.' : '3D model generated from seller photos.'}</p>}
          </div>
        </section>
      </div>
    </main>
    <StorefrontFooter />
  </>;
}
