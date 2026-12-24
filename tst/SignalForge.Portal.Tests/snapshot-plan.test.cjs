const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

class Element {
  constructor() {
    this.children = [];
    this.listeners = {};
    this.value = '';
    this._textContent = '';
    this.disabled = false;
  }
  get textContent() { return this._textContent; }
  set textContent(value) { this._textContent = value; this.children = []; }
  addEventListener(name, callback) { this.listeners[name] = callback; }
  replaceChildren(...children) { this.children = children; this._textContent = ''; }
  reportValidity() { return true; }
}

function createPage(fetch) {
  const elements = new Map();
  const document = {
    getElementById(id) {
      if (!elements.has(id)) elements.set(id, new Element());
      return elements.get(id);
    },
    createElement() { return new Element(); }
  };
  const context = vm.createContext({ document, fetch, console: { error() {} }, Date });
  const file = path.join(__dirname, '..', '..', 'src', 'SignalForge.Portal.Api', 'wwwroot', 'snapshot-plan.js');
  vm.runInContext(fs.readFileSync(file, 'utf8'), context, { filename: file });
  for (const [field, value] of Object.entries({ source: 'source', dataset: 'dataset', entity: 'MSFT', scope: 'quarterly' })) {
    document.getElementById(`snapshot-${field}`).value = value;
  }
  return {
    elements,
    submit: () => elements.get('snapshot-form').listeners.submit({ preventDefault() {} }),
    input: () => elements.get('snapshot-form').listeners.input()
  };
}

function success(decision) {
  return { ok: true, json: async () => ({ decisions: [decision] }) };
}

test('posts exact scope and displays the read-only decision and time', async () => {
  const requests = [];
  const page = createPage(async (url, options) => {
    requests.push({ url, options });
    return success({ action: 'SkipFresh', reason: 'Fresh', nextEligibleAt: '2026-12-25T09:00:00Z' });
  });
  page.elements.get('snapshot-entity').value = ' MSFT ';

  await page.submit();

  assert.equal(requests.length, 1);
  assert.equal(requests[0].url, '/api/sync/snapshot-plan');
  assert.equal(requests[0].options.method, 'POST');
  assert.deepEqual(JSON.parse(requests[0].options.body), {
    scopes: [{ source: 'source', dataset: 'dataset', entity: ' MSFT ', scope: 'quarterly' }]
  });
  const lines = page.elements.get('snapshot-result').children.map(child => child.textContent);
  assert.equal(lines[0], 'Decision: SkipFresh');
  assert.equal(lines[1], 'Reason: Fresh');
  assert.match(lines[2], /^Next eligible time: /);
  assert.notEqual(lines[2], 'Next eligible time: not specified');
  assert.equal(page.elements.get('snapshot-button').disabled, false);
});

test('shows server validation errors and does not present them as a decision', async () => {
  const page = createPage(async () => ({
    ok: false, status: 400, json: async () => ({ errors: { 'Scopes[0].Source': ['Value is required.'] } })
  }));

  await page.submit();

  assert.match(page.elements.get('snapshot-result').textContent, /Value is required/);
  assert.equal(page.elements.get('snapshot-result').children.length, 0);
  assert.equal(page.elements.get('snapshot-button').disabled, false);
});

test('input changes invalidate a pending result, even if changed back', async () => {
  let resolveResponse;
  const page = createPage(() => new Promise(resolve => { resolveResponse = resolve; }));
  const pending = page.submit();
  assert.equal(page.elements.get('snapshot-button').disabled, true);
  page.elements.get('snapshot-entity').value = 'AAPL';
  page.input();
  page.elements.get('snapshot-entity').value = 'MSFT';
  page.input();
  resolveResponse(success({ action: 'Fetch', reason: 'NeverChecked', nextEligibleAt: null }));

  await pending;

  assert.equal(page.elements.get('snapshot-result').children.length, 0);
  assert.equal(page.elements.get('snapshot-result').textContent, '');
  assert.equal(page.elements.get('snapshot-button').disabled, false);
});

test('unseen scope is shown without inventing an eligible time', async () => {
  const page = createPage(async () => success({ action: 'Fetch', reason: 'NeverChecked', nextEligibleAt: null }));

  await page.submit();

  const lines = page.elements.get('snapshot-result').children.map(child => child.textContent);
  assert.deepEqual(lines, ['Decision: Fetch', 'Reason: NeverChecked', 'Next eligible time: not specified']);
});

test('network failure replaces an earlier plan with an explicit error', async () => {
  let calls = 0;
  const page = createPage(async () => {
    calls++;
    if (calls === 1) return success({ action: 'Fetch', reason: 'NeverChecked', nextEligibleAt: null });
    throw new Error('network unavailable');
  });
  await page.submit();

  await page.submit();

  assert.match(page.elements.get('snapshot-result').textContent, /network unavailable/);
  assert.equal(page.elements.get('snapshot-result').children.length, 0);
  assert.equal(page.elements.get('snapshot-button').disabled, false);
});

test('malformed success response fails visibly rather than displaying a plan', async () => {
  const page = createPage(async () => ({ ok: true, json: async () => ({ decisions: [] }) }));

  await page.submit();

  assert.match(page.elements.get('snapshot-result').textContent, /invalid snapshot plan/);
  assert.equal(page.elements.get('snapshot-result').children.length, 0);
});
