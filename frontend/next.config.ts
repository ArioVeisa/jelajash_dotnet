import type { NextConfig } from 'next';

const backend = process.env.JELAJAH_API_BASE ?? 'http://127.0.0.1:5090';
const config: NextConfig = {
  output: 'standalone',
  poweredByHeader: false,
  devIndicators: false,
  async rewrites() { return [{ source: '/api/v1/:path*', destination: `${backend}/api/v1/:path*` }]; },
  async headers() {
    return [{ source: '/:path*', headers: [
      { key: 'X-Content-Type-Options', value: 'nosniff' },
      { key: 'Referrer-Policy', value: 'strict-origin-when-cross-origin' },
      { key: 'X-Frame-Options', value: 'DENY' },
    ] }];
  },
};
export default config;
