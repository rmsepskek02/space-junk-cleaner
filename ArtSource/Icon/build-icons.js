// 앱 아이콘 생성. 게임 스프라이트 SVG(로봇, Heavy 잔해, 명중 불꽃)를 벡터 그대로 합성해
// Assets/Art/Icon에 1024px PNG 4장(적응형 배경·전경, 원형, 사각)을 만든다.
// 사용법: node ArtSource/Icon/build-icons.js
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const root = path.join(__dirname, '..');
const outDir = path.join(root, '..', 'Assets', 'Art', 'Icon');
const svg = name => 'data:image/svg+xml;base64,' +
  Buffer.from(fs.readFileSync(path.join(root, 'Sprites', name + '.svg'))).toString('base64');

// 배경: 남색 우주, 성운, 별. 기기 모양으로 잘려도 어디든 채워져 있다.
const background = `
  <defs>
    <radialGradient id="space" cx="0.45" cy="0.42" r="0.75">
      <stop offset="0" stop-color="#16285a"/><stop offset="0.55" stop-color="#0b1632"/><stop offset="1" stop-color="#050a16"/>
    </radialGradient>
    <filter id="blur" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="70"/></filter>
    <radialGradient id="star"><stop offset="0" stop-color="#fff"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient>
  </defs>
  <rect width="1024" height="1024" fill="url(#space)"/>
  <g filter="url(#blur)" opacity="0.75">
    <ellipse cx="300" cy="760" rx="300" ry="190" fill="#4a2a86"/>
    <ellipse cx="760" cy="280" rx="280" ry="170" fill="#0f5a66"/>
    <ellipse cx="560" cy="540" rx="200" ry="140" fill="#1d3a86" opacity="0.7"/>
  </g>
  ${[[150,180,7],[860,140,5],[930,620,6],[120,520,5],[700,900,7],[420,120,4],[880,860,5],[240,940,4],[600,200,3],[980,380,4]]
    .map(([x,y,r]) => `<circle cx="${x}" cy="${y}" r="${r*3}" fill="url(#star)" opacity="0.8"/><circle cx="${x}" cy="${y}" r="${r*0.6}" fill="#fff"/>`).join('')}`;

// 전경: 로봇이 오른쪽 위 잔해를 레이저로 부수는 장면. 가운데 66% 안전 원(반지름 338) 안에 둔다.
// 로봇 중심 (400,630)에서 45도로 오른쪽 위를 향하고, 발사구는 중심에서 0.36칸(크기 300 기준 108px) 앞 (476,554).
// 잔해 중심 (640,390). 빔은 발사구에서 잔해 표면(중심에서 로봇 쪽 100px) (569,461)까지.
const foreground = `
  <defs>
    <filter id="glow" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="12"/></filter>
  </defs>
  <image href="${svg('Debris_Heavy_01')}" x="510" y="260" width="260" height="260" transform="rotate(14 640 390)"/>
  <line x1="476" y1="554" x2="569" y2="461" stroke="#6effd9" stroke-width="56" stroke-linecap="round" opacity="0.55" filter="url(#glow)"/>
  <line x1="476" y1="554" x2="569" y2="461" stroke="#6effd9" stroke-width="26" stroke-linecap="round"/>
  <line x1="476" y1="554" x2="569" y2="461" stroke="#ffffff" stroke-width="10" stroke-linecap="round"/>
  <image href="${svg('Fx_Impact_01')}" x="489" y="381" width="160" height="160"/>
  <image href="${svg('Robot_Body_01')}" x="250" y="480" width="300" height="300" transform="rotate(45 400 630)"/>
  <g fill="#c9d6df" stroke="#111a24" stroke-width="6" stroke-linejoin="round">
    <polygon points="560,560 590,552 582,580"/>
    <polygon points="610,520 632,514 628,536"/>
    <polygon points="500,410 524,402 518,428"/>
  </g>`;

const zoom = body => `<g transform="translate(512 512) scale(1.45) translate(-512 -512)">${body}</g>`;
const page = body => `<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024" viewBox="0 0 1024 1024">${body}</svg>`;
const icons = {
  Icon_Background: page(background),
  Icon_Foreground: page(foreground),
  // 원형·사각 아이콘은 기기가 잘라 내지 않고 전체를 보여 주므로, 가운데를 1.45배 키워 꽉 채운다.
  Icon_Legacy: page(`<clipPath id="sq"><rect width="1024" height="1024" rx="190"/></clipPath><g clip-path="url(#sq)">${zoom(background + foreground)}</g>`),
  Icon_Round: page(`<clipPath id="ci"><circle cx="512" cy="512" r="512"/></clipPath><g clip-path="url(#ci)">${zoom(background + foreground)}</g>`)
};

(async () => {
  fs.mkdirSync(outDir, { recursive: true });
  const browser = await chromium.launch();
  const p = await browser.newPage({ viewport: { width: 1024, height: 1024 }, deviceScaleFactor: 1 });
  for (const [name, content] of Object.entries(icons)) {
    await p.setContent(`<html><body style="margin:0;background:transparent">${content}</body></html>`);
    await p.waitForTimeout(150);
    const out = path.join(outDir, name + '.png');
    await p.locator('svg').screenshot({ path: out, omitBackground: true });
    console.log('rendered', path.relative(process.cwd(), out));
  }
  await browser.close();
})();
