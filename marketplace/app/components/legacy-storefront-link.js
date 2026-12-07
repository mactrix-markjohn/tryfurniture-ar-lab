'use client';

import { useEffect } from 'react';
import { productId } from '../../lib/catalogue.mjs';

export default function LegacyStorefrontLink() {
  useEffect(() => {
    function followLegacyHash() {
      const hash = location.hash;
      if (hash === '#seller') {
        location.replace('/sell' + location.search);
      } else if (hash.startsWith('#product-')) {
        const id = hash.slice('#product-'.length);
        if (productId.test(id)) location.replace(`/products/${id}`);
      }
    }
    followLegacyHash();
    window.addEventListener('hashchange', followLegacyHash);
    return () => window.removeEventListener('hashchange', followLegacyHash);
  }, []);
  return null;
}
