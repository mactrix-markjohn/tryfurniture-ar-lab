import Link from 'next/link';
import { notFound } from 'next/navigation';
import { price } from '../../../lib/catalogue.mjs';
import { projectId } from '../../../lib/firebase-admin.mjs';
import { sharedRooms, shareId } from '../../../lib/shared-room.mjs';
import { StorefrontFooter, StorefrontHeader } from '../../components/storefront';
import OrderRequest from './OrderRequest';

export const dynamic = 'force-dynamic';

export default async function SharedRoom({ params }) {
  const { id } = await params;
  if (!projectId || !shareId.test(id)) notFound();
  const room = (await sharedRooms().doc(id).get()).data();
  if (!room) notFound();
  const quantities = new Map();
  for (const item of room.items) quantities.set(item.listingId, (quantities.get(item.listingId) || 0) + 1);
  const total = room.products.reduce((sum, item) => sum + item.priceKobo * quantities.get(item.id), 0);
  const sellerCount = new Set(room.products.map(item => item.seller)).size;
  return <>
    <StorefrontHeader />
    <main className="store-container store-page">
      <header className="store-page-heading"><h1>{room.name}</h1><p>Saved room layout</p></header>
      <div className="store-detail">
        <section className="store-viewer" aria-label="Room preview">
          <model-viewer src={`/api/shared/${id}/model`} alt={`3D layout of ${room.name}`}
            camera-controls touch-action="pan-y" shadow-intensity="0.85"
            ar="" ar-modes="scene-viewer quick-look" ar-scale="fixed" ar-placement="floor">
            <button slot="ar-button" className="room-ar">View room in AR</button>
          </model-viewer>
          <p>Drag to rotate. Open on a supported phone to preview the saved arrangement in AR.</p>
        </section>
        <section className="store-panel">
          <h2>Furniture in this room</h2>
          <p className="store-meta">{room.items.length} {room.items.length === 1 ? 'piece' : 'pieces'} · {sellerCount} {sellerCount === 1 ? 'seller' : 'sellers'}</p>
          <ul className="workspace-list store-room-items">{room.products.map(item => <li key={item.id}>
            <div>
              <Link href={`/products/${item.id}`}><strong>{item.name}</strong></Link>
              <span className="store-meta">{item.seller} · Qty {quantities.get(item.id)}</span>
            </div>
            <strong>{price(quantities.get(item.id) * item.priceKobo)}</strong>
          </li>)}</ul>
          <p className="store-room-total"><strong>Furniture subtotal</strong><strong>{price(total)}</strong></p>
          <a className="button" href="#request">Request these pieces</a>
        </section>
      </div>
      <section className="store-block store-request" id="request">
        <h2>Request an order</h2>
        <p>The sellers will confirm availability and delivery with you.</p>
        <OrderRequest room={id} />
      </section>
    </main>
    <StorefrontFooter />
  </>;
}
