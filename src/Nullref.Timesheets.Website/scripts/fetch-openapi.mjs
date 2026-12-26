// Fetches the live API's contract into openapi.json. Usage: npm run generate (API on http://localhost:6280).
// The committed openapi.json is also written by WebsiteApi.Tests/ApiSpecTest, so this is only needed to pull from a running instance.
import { writeFile } from 'node:fs/promises'

const url = process.env.OPENAPI_URL ?? 'http://localhost:6280/swagger/v1/swagger.json'
const res = await fetch(url)
if (!res.ok) throw new Error(`GET ${url} failed with ${res.status}`)
await writeFile(
  new URL('../openapi.json', import.meta.url),
  JSON.stringify(await res.json(), null, 2) + '\n',
)
console.log(`openapi.json updated from ${url}`)
