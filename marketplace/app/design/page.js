import Link from 'next/link';
import { StorefrontFooter, StorefrontHeader } from '../components/storefront';

export const metadata = { title: 'Design a room | TryFurniture' };

export default function DesignRoom() {
  return <>
    <StorefrontHeader />
    <main className="store-container store-page">
      <div className="store-detail">
        <img className="store-design-photo" src="/storefront/room-phone.webp" width="740" height="1280" alt="Catalogue furniture arranged in a room" />
        <section className="store-detail-copy">
          <h1>Design a room</h1>
          <p>The TryFurniture companion lets you place furniture from the marketplace in a real room and arrange it at full size.</p>
          <ol className="store-design-steps">
            <li>Open the companion and connect your marketplace account.</li>
            <li>Scan the floor, choose pieces, then drag and rotate them in live AR.</li>
            <li>Save your layout and share the web link with your client.</li>
          </ol>
          <Link href="/browse">Browse the catalogue</Link>
        </section>
      </div>
    </main>
    <StorefrontFooter />
  </>;
}
