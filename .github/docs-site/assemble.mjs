// Combines the built stable and beta DocFX sites into one GitHub Pages site and adds the version picker to every page.
// Usage: node assemble.mjs <stable-site> <beta-site> <output>
import { cp, readdir, readFile, stat, writeFile } from 'node:fs/promises';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const [stableSite, betaSite, output] = process.argv.slice(2);
if (!output) {
  throw new Error('Usage: node assemble.mjs <stable-site> <beta-site> <output>');
}

const assets = dirname(fileURLToPath(import.meta.url));

const addVersion = async (site, version, destination) => {
  // An incomplete build must stop the deploy instead of replacing the live site.
  for (const page of ['index.html', 'docs/introduction.html', 'api/S1API.html']) {
    await stat(join(site, page));
  }
  await stat(join(site, 'beta')).then(
    () => { throw new Error(`${site} already has a beta folder, which the combined site needs.`); },
    (error) => { if (error.code !== 'ENOENT') throw error; }
  );

  let pages = 0;
  for (const file of await readdir(site, { recursive: true })) {
    if (!file.endsWith('.html')) {
      continue;
    }

    const path = join(site, file);
    const html = await readFile(path, 'utf8');
    // DocFX also writes HTML fragments, such as toc.html, that are not pages.
    if (!html.includes('</head>')) {
      continue;
    }

    const root = relative(dirname(path), site).replaceAll('\\', '/') || '.';
    const tags = `<link rel="stylesheet" href="${root}/public/versions.css">
  <script type="module" src="${root}/public/versions.js" data-docs-version="${version}" data-docs-root="${root}/"></script>
  </head>`;
    await writeFile(path, html.replace('</head>', () => tags));
    pages++;
  }

  for (const asset of ['versions.js', 'versions.css']) {
    await cp(join(assets, asset), join(site, 'public', asset));
  }
  await cp(site, destination, { recursive: true });
  console.log(`${version}: ${pages} pages`);
};

await addVersion(stableSite, 'stable', output);
await addVersion(betaSite, 'beta', join(output, 'beta'));
