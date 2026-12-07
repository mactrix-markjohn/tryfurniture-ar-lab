import { redirect } from 'next/navigation';
import { findListings, product } from '../lib/store.mjs';
import LegacyStorefrontLink from './components/legacy-storefront-link';
import { StorefrontFooter, StorefrontHeader, StorefrontHome } from './components/storefront';

export const dynamic = 'force-dynamic';

export default async function Marketplace({ searchParams }) {
  const { connect, listing } = await searchParams;
  if (typeof connect === 'string') redirect(`/sell?connect=${encodeURIComponent(connect)}`);
  if (typeof listing === 'string') redirect(`/sell?listing=${encodeURIComponent(listing)}`);

  let products = [];
  let catalogStatus = 'ready';
  try {
    products = (await findListings('published', 4)).map(product);
  } catch (error) {
    console.error('Could not load featured listings:', error.message);
    catalogStatus = 'error';
  }

  return <>
    <LegacyStorefrontLink />
    <StorefrontHeader />
    <main className="store-container">
      <StorefrontHome products={products} catalogStatus={catalogStatus} />
    </main>
    <StorefrontFooter />
  </>;
}
