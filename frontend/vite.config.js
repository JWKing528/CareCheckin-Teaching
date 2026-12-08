import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  base: '/',
  server: {
    host: '0.0.0.0',   // 允許外部裝置（手機）連線
    port: 5173,
    // Vite 預設會擋「不認識的網域」，用 ngrok 時必須加入，否則會看到 Blocked request 錯誤
    allowedHosts: ['.ngrok-free.app', '.ngrok-free.dev', '.ngrok.app'],
    // 前端與 API 走同一個網域：只需要一條 ngrok tunnel，也不會有 CORS 問題
    // Webhook 網址 = https://你的網域/api/line/webhook，也會經由這裡轉到後端
    proxy: {
      '/api': { target: 'http://localhost:6785', changeOrigin: true },
    },
  },
})
