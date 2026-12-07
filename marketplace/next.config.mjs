export default {
  distDir: process.env.TRYFURNITURE_PREVIEW === '1' ? '.next-preview' : '.next',
  agentRules: false,
  devIndicators: false,
  serverExternalPackages: ['firebase-admin'],
};
