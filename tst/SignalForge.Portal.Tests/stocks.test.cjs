const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

class Element {
  constructor() { this.children = []; this.textContent = ''; }
  append(child) { this.children.push(child); }
  replaceChildren(...children) { this.children = children; }
}

async function createPage(fetch) {
  const elements = new Map();
  const document = {
    getElementById(id) {
      if (!elements.has(id)) elements.set(id, new Element());
      return elements.get(id);
    },
    createElement() { return new Element(); }
  };
  const context = vm.createContext({ document, fetch, console: { error() {} } });
  const file = path.join(__dirname, '..', '..', 'src', 'SignalForge.Portal.Api', 'wwwroot', 'stocks.js');
  vm.runInContext(fs.readFileSync(file, 'utf8'), context, { filename: file });
  await new Promise(resolve => setImmediate(resolve));
  return elements;
}

const evidence = { source: 'source', observedAt: '2026-12-24T12:00:00Z', effectiveFrom: null, effectiveThrough: null, reviewStatus: 'NeedsReview' };

test('shows issuer, classification and uncertain source evidence', async () => {
  const requests = [];
  const page = await createPage(async url => {
    requests.push(url);
    return { ok: true, json: async () => ({ securities: [{
      id: 'security-1', securityType: 'Common share', listings: [{ ...evidence, ticker: 'A', exchange: 'TEST' }],
      issuers: [{ ...evidence, name: '<Test>', classifications: [{ ...evidence, scheme: 'Example', version: '1', code: '10', name: 'Industry', parentName: 'Sector' }] }]
    }], hasMore: false }) };
  });
  const article = page.get('securities').children[0];
  const lines = article.children.map(child => child.textContent);
  assert.deepEqual(requests, ['/api/reference/securities']);
  assert.equal(page.get('reference-status').textContent, 'Showing 1 securities.');
  assert.ok(lines.some(line => line.includes('A (TEST)') && line.includes('unknown to unknown') && line.includes('NeedsReview')));
  assert.ok(lines.some(line => line.includes('<Test>') && line.includes('source')));
  assert.ok(lines.some(line => line.includes('Example 1: Sector / Industry (10)')));
});

test('shows an honest empty state and explicit errors', async () => {
  const empty = await createPage(async () => ({ ok: true, json: async () => ({ securities: [], hasMore: false }) }));
  assert.equal(empty.get('reference-status').textContent, 'No securities have been imported yet.');
  const failed = await createPage(async () => ({ ok: false, status: 500 }));
  assert.match(failed.get('reference-status').textContent, /HTTP 500/);
  assert.equal(failed.get('securities').children.length, 0);
});

test('reports when the first 50 results are incomplete', async () => {
  const page = await createPage(async () => ({ ok: true, json: async () => ({ securities: [{ id: '1', securityType: 'Share', listings: [], issuers: [] }], hasMore: true }) }));
  assert.match(page.get('reference-status').textContent, /additional records are not shown/);
});
