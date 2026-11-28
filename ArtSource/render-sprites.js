// ArtSource/Sprites/*.svg는 Assets/Art/Sprites로, ArtSource/UI/*.svg는 Assets/Art/UI로 같은 이름의 PNG를 렌더링한다.
// 사용법: node ArtSource/render-sprites.js [파일명.svg ...]  (생략하면 전부)
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const folders = ['Sprites', 'UI'].map(name => ({
  src: path.join(__dirname, name),
  out: path.join(__dirname, '..', 'Assets', 'Art', name)
})).filter(f => fs.existsSync(f.src));

(async () => {
  const wanted = process.argv.slice(2);
  const jobs = folders.flatMap(f => fs.readdirSync(f.src)
    .filter(n => n.endsWith('.svg') && (!wanted.length || wanted.includes(n)))
    .map(n => ({ name: n, srcDir: f.src, outDir: f.out })));
  const browser = await chromium.launch();
  const page = await browser.newPage({ deviceScaleFactor: 1 });
  for (const { name, srcDir, outDir } of jobs) {
    fs.mkdirSync(outDir, { recursive: true });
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
