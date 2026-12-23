const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

class Element {
  constructor(tagName = '') {
    this.tagName = tagName;
    this.children = [];
    this.listeners = {};
    this.value = '';
    this.textContent = '';
  }
  append(...children) { this.children.push(...children); }
  replaceChildren(...children) { this.children = children; }
  setAttribute() {}
  removeAttribute() {}
  addEventListener(name, callback) { this.listeners[name] = callback; }
  focus() { this.focused = true; }
  click() { this.listeners.click(); }
}

async function createPage(availableSources) {
  const elements = new Map();
  const document = {
    getElementById(id) {
      if (!elements.has(id)) elements.set(id, new Element());
      return elements.get(id);
    },
    createElement(tagName) { return new Element(tagName); },
    createTextNode(value) { return { textContent: value }; }
  };
  const requests = [];
  const context = vm.createContext({
    document,
    console,
    Date,
    setTimeout() { return 1; },
    clearTimeout() {},
    async fetch(url, options) {
      requests.push({ url, options });
      if (url === '/api/sync/sources') return { ok: true, json: async () => availableSources };
      if (url === '/api/sync/jobs?limit=20') return { ok: true, json: async () => [] };
      throw new Error(`Unexpected request: ${url}`);
    }
  });
  const file = path.join(__dirname, '..', '..', 'src', 'SignalForge.Portal.Api', 'wwwroot', 'sync.js');
  vm.runInContext(fs.readFileSync(file, 'utf8'), context, { filename: file });
  await new Promise(resolve => setImmediate(resolve));
  return { context, elements, requests };
}

function render(context, overrides = {}) {
  context.jobForTest = {
    id: 'job-1', source: 'finra', status: 'Failed', stage: 'Waiting', completedCount: 1,
    totalCount: 2, fromDate: '2026-12-22', toDate: '2026-12-23',
    createdAt: '2026-12-23T12:00:00Z', finishedAt: '2026-12-23T12:01:00Z',
    cancellationRequested: false, errorCode: 'BeforePublicationCheck', errorMessage: 'Try later', ...overrides
  };
  return vm.runInContext('renderJob(jobForTest)', context);
}

test('prepare retry copies failed job inputs without submitting', async () => {
  const page = await createPage([{ key: 'finra', displayName: 'FINRA', description: 'FINRA details' }]);
  page.elements.get('preview').append(new Element('p'));
  const job = render(page.context);
  const button = job.children.find(child => child.textContent === 'Prepare retry');
  assert.ok(button);

  button.click();

  assert.equal(page.elements.get('source').value, 'finra');
  assert.equal(page.elements.get('source-description').textContent, 'FINRA details');
  assert.equal(page.elements.get('from-date').value, '2026-12-22');
  assert.equal(page.elements.get('to-date').value, '2026-12-23');
  assert.equal(page.elements.get('preview').children.length, 0);
  assert.equal(page.elements.get('preview-button').focused, true);
  assert.match(page.elements.get('form-message').textContent, /nothing has been submitted/);
  assert.equal(page.requests.length, 2);
});

test('retired source cannot overwrite form or submit a retry', async () => {
  const page = await createPage([]);
  page.elements.get('from-date').value = '2026-01-01';
  const job = render(page.context, { status: 'Cancelled' });
  const button = job.children.find(child => child.textContent === 'Prepare retry');

  button.click();

  assert.equal(page.elements.get('from-date').value, '2026-01-01');
  assert.match(page.elements.get('form-message').textContent, /no longer available/);
  assert.equal(page.requests.length, 2);
});

test('active and completed jobs do not offer retry', async () => {
  const page = await createPage([{ key: 'finra', displayName: 'FINRA', description: 'FINRA details' }]);
  for (const status of ['Queued', 'Running', 'Completed']) {
    const job = render(page.context, { status });
    assert.equal(job.children.some(child => child.textContent === 'Prepare retry'), false);
  }
  const missingRange = render(page.context, { fromDate: null });
  assert.equal(missingRange.children.some(child => child.textContent === 'Prepare retry'), false);
});
