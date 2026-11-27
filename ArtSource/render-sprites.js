// ArtSource/Sprites/*.svg를 같은 이름의 PNG로 Assets/Art/Sprites에 렌더링한다.
// 사용법: node ArtSource/render-sprites.js [파일명.svg ...]
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const srcDir = path.join(__dirname, 'Sprites');
const outDir = path.join(__dirname, '..', 'Assets', 'Art', 'Sprites');

(async () => {
  const names = process.argv.slice(2).length
    ? process.argv.slice(2)
    : fs.readdirSync(srcDir).filter(f => f.endsWith('.svg'));
  fs.mkdirSync(outDir, { recursive: true });
  const browser = await chromium.launch();
  const page = await browser.newPage({ deviceScaleFactor: 1 });
  for (const name of names) {
    const svg = fs.readFileSync(path.join(srcDir, name), 'utf8');
    const w = +svg.match(/width="(\d+)"/)[1];
    const h = +svg.match(/height="(\d+)"/)[1];
    await page.setViewportSize({ width: w, height: h });
    await page.setContent(`<html><body style="margin:0;background:transparent">${svg}</body></html>`);
    const out = path.join(outDir, name.replace(/\.svg$/, '.png'));
    await page.locator('svg').screenshot({ path: out, omitBackground: true });
    console.log('rendered', path.relative(process.cwd(), out));
  }
  await browser.close();
})();
