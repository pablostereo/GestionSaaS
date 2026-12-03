import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// En desarrollo, /api y /uploads se redirigen a la GestionSaaS.Api (perfil "http" de launchSettings)
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:5024',
      '/uploads': 'http://localhost:5024'   // imágenes de productos (almacenamiento local de la Api)
    }
  }
})
