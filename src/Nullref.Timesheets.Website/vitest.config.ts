import { defineConfig, mergeConfig } from 'vitest/config'
import viteConfig from './vite.config'

export default mergeConfig(
  viteConfig,
  defineConfig({
    test: {
      // Node by default: the lib/ tests are pure functions. Component (.tsx) tests opt into jsdom below.
      environment: 'node',
      environmentMatchGlobs: [['src/**/*.test.tsx', 'jsdom']],
      globals: true,
      setupFiles: ['./src/test/setup.ts'],
      include: ['src/**/*.test.{ts,tsx}'],
      css: false,
    },
  }),
)
