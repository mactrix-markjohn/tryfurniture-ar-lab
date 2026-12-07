import Script from 'next/script';
import './style.css';

export const metadata = {
  title: 'TryFurniture — Marketplace',
  description: 'Preview furniture in 3D and turn product photos into new listings.',
};

export default function Layout({ children }) {
  return <html lang="en">
    <body>{children}
      <Script type="module" src="https://ajax.googleapis.com/ajax/libs/model-viewer/4.1.0/model-viewer.min.js" />
    </body>
  </html>;
}
