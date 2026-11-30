// 과제 소개서 PDF 만들기: node _docs/submission/render.js
// report.html을 Chromium(Playwright)으로 A4 PDF로 인쇄하고, 쪽마다 내용이 아래 쪽번호 줄을 넘는지 검사한다.
const { chromium } = require('playwright');
const path = require('path');
(async () => {
  const dir = __dirname;
  // PDF는 Unity 프로젝트 창에서도 보이도록 Assets/_Docs에 둔다.
  const out = path.join(dir, '..', '..', 'Assets', '_Docs', '우주청소로봇_과제소개서.pdf');
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.goto('file://' + path.join(dir, 'report.html'));
  await page.evaluate(() => document.fonts.ready);
  const overflow = await page.evaluate(() => [...document.querySelectorAll('.page')].map((p, i) => {
    const folio = p.querySelector('.folio');
    if (!folio) return null;
    let max = 0;
    p.querySelectorAll('*').forEach(e => { if (!e.closest('.folio')) max = Math.max(max, e.getBoundingClientRect().bottom); });
    return max > folio.getBoundingClientRect().top ? i + 1 : null;
  }).filter(Boolean));
  if (overflow.length) console.log('넘친 쪽:', overflow.join(', '));
  await page.pdf({ path: out, format: 'A4', printBackground: true, preferCSSPageSize: true });
  await browser.close();
  console.log('저장:', out);
})();
