// Tạo trang web vào site/dist. Trang hướng dẫn lấy thẳng từ src/Instruction.md.
import { readFileSync, writeFileSync, mkdirSync, cpSync, rmSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const here = new URL('./', import.meta.url);
const read = p => readFileSync(new URL(p, here), 'utf8').replace(/^\uFEFF/, '').replace(/\r\n/g, '\n');
const site = 'https://duongcongnha.github.io/PinyinTelex/';
const repo = 'https://github.com/duongcongnha/PinyinTelex';
const download = `${repo}/releases/latest/download/PinyinTelex.exe`;
const version = read('../src/PinyinTelex.csproj').match(/<Version>(.+?)<\/Version>/)[1];

const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
const inline = s => esc(s).replace(/`([^`]+)`/g, '<code>$1</code>').replace(/\*\*(.+?)\*\*/g, '<b>$1</b>');
const slug = s => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D')
  .toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');

// Chỉ hỗ trợ những cú pháp Markdown mà Instruction.md đang dùng.
function markdown(text) {
  const toc = [], out = [];
  for (const block of text.replace(/<!--[\s\S]*?-->\n?/g, '').split(/\n\s*\n/).map(b => b.trim()).filter(Boolean)) {
    const lines = block.split('\n').map(l => l.trim());
    const heading = block.match(/^(#{1,3}) (.+)$/);
    if (heading) {
      const [, marks, title] = heading;
      if (marks.length === 1) continue;
      const id = slug(title);
      if (marks.length === 2) toc.push(`<li><a href="#${id}">${inline(title)}</a></li>`);
      out.push(`<h${marks.length} id="${id}">${inline(title)}</h${marks.length}>`);
    } else if (lines[0].startsWith('|')) {
      const row = (l, t) => '<tr>' + l.slice(1, -1).split('|').map(c => `<${t}>${inline(c.trim())}</${t}>`).join('') + '</tr>';
      out.push(`<div class="scroll"><table><thead>${row(lines[0], 'th')}</thead><tbody>${lines.slice(2).map(l => row(l, 'td')).join('')}</tbody></table></div>`);
    } else if (lines.every(l => l.startsWith('- '))) {
      out.push(`<ul>${lines.map(l => `<li>${inline(l.slice(2))}</li>`).join('')}</ul>`);
    } else if (lines.every(l => /^\d+\. /.test(l))) {
      out.push(`<ol>${lines.map(l => `<li>${inline(l.replace(/^\d+\. /, ''))}</li>`).join('')}</ol>`);
    } else if (lines[0].startsWith('>')) {
      out.push(`<blockquote><p>${inline(lines.map(l => l.replace(/^> ?/, '')).join(' '))}</p></blockquote>`);
    } else {
      out.push(`<p>${inline(lines.join(' '))}</p>`);
    }
  }
  return { toc: toc.join(''), html: out.join('\n') };
}

const appData = {
  '@context': 'https://schema.org', '@type': 'SoftwareApplication',
  name: 'PinyinTelex', url: site, downloadUrl: download, softwareVersion: version,
  description: 'Bộ gõ pinyin có dấu thanh và tiếng Việt Telex cho Windows.',
  applicationCategory: 'UtilitiesApplication', operatingSystem: 'Windows 10, Windows 11',
  inLanguage: 'vi', image: site + 'img/icon.png', screenshot: site + 'img/bang-dieu-khien.png',
  license: repo + '/blob/main/LICENSE', sameAs: repo,
  offers: { '@type': 'Offer', price: '0', priceCurrency: 'VND' },
};
const guide = markdown(read('../src/Instruction.md'));
const pages = [
  {
    path: '', base: './', body: read('index.html'),
    title: 'PinyinTelex: bộ gõ pinyin có dấu và tiếng Việt cho Windows',
    description: 'Bộ gõ miễn phí cho Windows: gõ ni3hao3 ra nǐhǎo, gõ tiếng Việt kiểu Telex như UniKey, dùng chung với Sogou để gõ chữ Hán. Không cần cài đặt.',
    head: `<script type="application/ld+json">${JSON.stringify(appData)}</script>`,
  },
  {
    path: 'huong-dan/', base: '../', head: '',
    title: 'Cách gõ pinyin có dấu trên máy tính Windows - PinyinTelex',
    description: 'Hướng dẫn gõ pinyin có dấu thanh (mā má mǎ mà, ü) và tiếng Việt Telex trên Windows bằng PinyinTelex, dùng với Sogou, phím tắt và xử lý sự cố.',
    body: `<div class="band"><article class="in doc"><h1>Cách gõ pinyin có dấu và tiếng Việt trên Windows</h1>
<p style="margin-top:18px">Hướng dẫn dùng PinyinTelex, bộ gõ miễn phí cho Windows. <a href="{{download}}">Tải PinyinTelex.exe</a></p>
<nav aria-label="Mục lục"><ul class="toc">${guide.toc}</ul></nav>
${guide.html}</article></div>`,
  },
];

const dist = new URL('dist/', here);
rmSync(dist, { recursive: true, force: true });
cpSync(fileURLToPath(new URL('static/', here)), fileURLToPath(dist), { recursive: true });
const layout = read('layout.html');
for (const page of pages) {
  const vars = { ...page, site, repo, download, version, url: site + page.path };
  const fill = s => s.replace(/\{\{(\w+)\}\}/g, (_, k) => { if (!(k in vars)) throw new Error(`Thiếu {{${k}}}`); return vars[k]; });
  mkdirSync(new URL(page.path, dist), { recursive: true });
  writeFileSync(new URL(page.path + 'index.html', dist), fill(fill(layout)));
}
writeFileSync(new URL('sitemap.xml', dist), `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${pages.map(p => `<url><loc>${site}${p.path}</loc></url>`).join('\n')}
</urlset>
`);
console.log(`Đã tạo ${pages.length} trang, phiên bản ${version}`);
