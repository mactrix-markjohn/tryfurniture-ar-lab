import Link from 'next/link';
import { StorefrontFooter, StorefrontHeader } from '../../components/storefront';

export default function ProductUnavailable() {
  return <>
    <StorefrontHeader />
    <main className="store-container store-page">
      <div className="store-page-heading"><h1>Product unavailable</h1><p>This listing may have been removed.</p></div>
      <Link href="/browse" className="button">Browse furniture</Link>
    </main>
    <StorefrontFooter />
  </>;
}
