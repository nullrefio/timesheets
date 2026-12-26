// Fails when src/lib/api-schema.d.ts is not what openapi-typescript produces from the committed openapi.json.
import { execFileSync } from 'node:child_process'
import { readFileSync, mkdtempSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

const dir = mkdtempSync(join(tmpdir(), 'api-types-'))
const out = join(dir, 'api-schema.d.ts')
execFileSync('npx', ['openapi-typescript', 'openapi.json', '-o', out], {
  stdio: 'inherit',
  shell: process.platform === 'win32',
})
const norm = (s) => s.replace(/\r\n/g, '\n')
if (norm(readFileSync(out, 'utf8')) !== norm(readFileSync('src/lib/api-schema.d.ts', 'utf8'))) {
  console.error('src/lib/api-schema.d.ts is stale: run `npm run api:types` and commit the result.')
  process.exit(1)
}
console.log('api-schema.d.ts matches openapi.json')
