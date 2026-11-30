import path from "path"
import tailwindcss from "@tailwindcss/vite"
import react from "@vitejs/plugin-react"
import { defineConfig } from "vitest/config"
import { loadEnv } from "vite"

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, import.meta.dirname, "VITE_")
  const target = env.VITE_API_BASE_URL?.trim().replace(/\/+$/, "")
  return {
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      "@": path.resolve(import.meta.dirname, "./src"),
    },
  },
  server: {
    proxy: env.VITE_USE_DEV_PROXY === "true" && target ? {
      "/api": {
        target,
        changeOrigin: true,
        rewrite: (url: string) => url.replace(/^\/api(?=\/|$)/, ""),
      },
    } : undefined,
  },
  }
})
