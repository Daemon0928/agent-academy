import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import { VitePWA } from 'vite-plugin-pwa'

// https://vite.dev/config/
export default defineConfig({
  plugins: [
    react(),
    VitePWA({
      registerType: 'autoUpdate',
      includeAssets: ['favicon.svg', 'apple-touch-icon.png'],
      manifest: {
        name: 'AgentAcademy',
        short_name: 'AgentAcademy',
        description:
          'A practical .NET curriculum for building reliable AI agents, from LLM fundamentals to RAG, MCP, security, and memory.',
        theme_color: '#070b14',
        background_color: '#070b14',
        display: 'standalone',
        start_url: '/',
        icons: [
          { src: '/pwa-192.png', sizes: '192x192', type: 'image/png' },
          { src: '/pwa-512.png', sizes: '512x512', type: 'image/png' },
          { src: '/pwa-maskable-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
        ],
      },
      workbox: {
        // API and content requests must reach the server, never the SPA fallback
        navigateFallbackDenylist: [/^\/api\//, /^\/content\//],
        runtimeCaching: [
          {
            // Curriculum, lessons and quiz definitions: usable offline, refreshed when online
            urlPattern: ({ url, request }) =>
              request.method === 'GET' &&
              (url.pathname === '/api/curriculum' ||
                url.pathname.startsWith('/api/lessons/') ||
                url.pathname.startsWith('/api/modules/')),
            handler: 'NetworkFirst',
            options: {
              cacheName: 'api-content',
              networkTimeoutSeconds: 4,
              expiration: { maxEntries: 200, maxAgeSeconds: 60 * 60 * 24 * 30 },
            },
          },
          {
            // Lesson diagrams/images
            urlPattern: ({ url }) => url.pathname.startsWith('/content/'),
            handler: 'StaleWhileRevalidate',
            options: {
              cacheName: 'lesson-assets',
              expiration: { maxEntries: 300, maxAgeSeconds: 60 * 60 * 24 * 30 },
            },
          },
        ],
      },
    }),
  ],
  server: {
    proxy: {
      '/api': {
        target: 'http://localhost:5210',
        changeOrigin: true,
      },
    },
  },
})
