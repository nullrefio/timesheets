import { Config } from '@remotion/cli/config';
import fs from 'node:fs';
// Set REMOTION_BROWSER to a Chrome/Chromium/headless-shell executable to reuse one; otherwise Remotion downloads its own on first render.
const browser = process.env.REMOTION_BROWSER;
if (browser && fs.existsSync(browser)) Config.setBrowserExecutable(browser);
Config.setOverwriteOutput(true);
Config.setChromiumOpenGlRenderer('swangle');
