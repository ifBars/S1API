// Added to every page by assemble.mjs. Stable is served from the site root and beta from /beta/.
const script = document.querySelector('script[data-docs-version]');
const version = script.dataset.docsVersion;
const versionRoot = new URL(script.dataset.docsRoot, window.location.href);
const siteRoot = version === 'beta' ? new URL('../', versionRoot) : versionRoot;
const roots = { stable: siteRoot, beta: new URL('beta/', siteRoot) };

let latestChoice = 0;

const openVersion = async (target) => {
  const choice = ++latestChoice;
  if (target === version) {
    return;
  }

  const page = window.location.pathname.slice(versionRoot.pathname.length);
  const samePage = new URL(page, roots[target]);
  const exists = await fetch(samePage, { method: 'HEAD' }).then((response) => response.ok, () => false);
  // The reader picked again while the page was being looked up.
  if (choice !== latestChoice) {
    return;
  }

  samePage.hash = window.location.hash;
  window.location.assign(exists ? samePage : roots[target]);
};

const addPicker = () => {
  const label = document.createElement('label');
  label.className = 's1-version';
  label.innerHTML = `
    <span class="visually-hidden">Documentation version</span>
    <select class="form-select form-select-sm">
      <option value="stable">Stable</option>
      <option value="beta">Beta</option>
    </select>`;

  const select = label.querySelector('select');
  select.value = version;
  select.addEventListener('change', () => openVersion(select.value));
  // The browser can restore the other choice when the reader comes back to this page.
  window.addEventListener('pageshow', () => { select.value = version; });
  document.querySelector('.navbar-brand')?.after(label);
};

const addBetaNotice = () => {
  const notice = document.createElement('div');
  notice.className = 's1-beta-notice';
  notice.setAttribute('role', 'note');
  notice.innerHTML = `
    <span>These docs cover S1API's beta, for the Schedule I beta game build.</span>
    <a href="${roots.stable.href}">View the stable docs</a>`;
  notice.querySelector('a').addEventListener('click', (event) => {
    if (event.ctrlKey || event.metaKey || event.shiftKey) {
      return;
    }
    event.preventDefault();
    openVersion('stable');
  });
  document.querySelector('body > header')?.after(notice);
};

addPicker();
if (version === 'beta') {
  addBetaNotice();
}
