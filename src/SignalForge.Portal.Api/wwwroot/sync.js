const pollIntervalMilliseconds = 2000;
let sources = [];
let timer;

const status = document.getElementById('status');
const jobsContainer = document.getElementById('jobs');
const formMessage = document.getElementById('form-message');
const sourceSelect = document.getElementById('source');
const sourceDescription = document.getElementById('source-description');

function isoDate(date) {
  return date.toISOString().slice(0, 10);
}

function sourceName(key) {
  return sources.find(source => source.key === key)?.displayName ?? key;
}

function formatTime(value) {
  return value ? new Date(value).toLocaleString() : '-';
}

function addLine(parent, label, value) {
  const paragraph = document.createElement('p');
  const heading = document.createElement('strong');
  heading.textContent = `${label}: `;
  paragraph.append(heading, document.createTextNode(value));
  parent.append(paragraph);
}

function renderJob(job) {
  const article = document.createElement('article');
  article.className = `job job-${job.status.toLowerCase()}`;

  const title = document.createElement('h3');
  title.textContent = `${sourceName(job.source)} (${job.fromDate ?? '?'} to ${job.toDate ?? '?'})`;
  article.append(title);

  addLine(article, 'Status', job.cancellationRequested && job.status === 'Running' ? 'Running, cancellation requested' : job.status);
  addLine(article, 'Stage', job.stage);

  const progress = document.createElement('progress');
  progress.max = job.totalCount ?? 0;
  progress.value = job.completedCount;
  progress.setAttribute('aria-label', 'Sync progress');
  if (!job.totalCount) progress.removeAttribute('value');
  article.append(progress);
  addLine(article, 'Progress', job.totalCount ? `${job.completedCount} of ${job.totalCount} days` : 'waiting');

  addLine(article, 'Queued', formatTime(job.createdAt));
  addLine(article, 'Finished', formatTime(job.finishedAt));
  if (job.errorMessage) addLine(article, `Error (${job.errorCode})`, job.errorMessage);

  if ((job.status === 'Queued' || job.status === 'Running') && !job.cancellationRequested) {
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = 'Cancel';
    button.addEventListener('click', () => cancelJob(job.id));
    article.append(button);
  }
  return article;
}

async function refreshJobs() {
  try {
    const response = await fetch('/api/sync/jobs?limit=20');
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    const jobs = await response.json();
    jobsContainer.replaceChildren(...jobs.map(renderJob));
    status.textContent = jobs.length ? `Updated ${new Date().toLocaleTimeString()}.` : 'No jobs yet.';
  } catch (error) {
    status.textContent = 'Could not load jobs. The database or portal may be unavailable; retrying.';
    console.error('Failed to load jobs', error);
  }
  clearTimeout(timer);
  timer = setTimeout(refreshJobs, pollIntervalMilliseconds);
}

async function cancelJob(id) {
  const response = await fetch(`/api/sync/jobs/${id}/cancel`, { method: 'POST' });
  formMessage.textContent = response.ok ? 'Cancellation requested.' : 'The job could not be cancelled; it may already be finished.';
  await refreshJobs();
}

async function submitJob(event) {
  event.preventDefault();
  const button = document.getElementById('submit-button');
  button.disabled = true;
  try {
    const response = await fetch('/api/sync/jobs', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        source: sourceSelect.value,
        fromDate: document.getElementById('from-date').value,
        toDate: document.getElementById('to-date').value
      })
    });
    if (response.status === 202) {
      formMessage.textContent = 'Job queued.';
    } else {
      const problem = await response.json().catch(() => ({}));
      const messages = problem.errors ? Object.values(problem.errors).flat() : [problem.title ?? `HTTP ${response.status}`];
      formMessage.textContent = messages.join(' ');
    }
    await refreshJobs();
  } catch (error) {
    formMessage.textContent = 'The job could not be queued. Please try again.';
    console.error('Failed to queue job', error);
  } finally {
    button.disabled = false;
  }
}

async function initialize() {
  const today = new Date();
  const start = new Date(today);
  start.setDate(start.getDate() - 7);
  document.getElementById('from-date').value = isoDate(start);
  document.getElementById('to-date').value = isoDate(today);
  document.getElementById('job-form').addEventListener('submit', submitJob);

  try {
    const response = await fetch('/api/sync/sources');
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    sources = await response.json();
    for (const source of sources) {
      const option = document.createElement('option');
      option.value = source.key;
      option.textContent = source.displayName;
      sourceSelect.append(option);
    }
    const showDescription = () => { sourceDescription.textContent = sources.find(s => s.key === sourceSelect.value)?.description ?? ''; };
    sourceSelect.addEventListener('change', showDescription);
    showDescription();
  } catch (error) {
    formMessage.textContent = 'Could not load the available sources.';
    console.error('Failed to load sources', error);
  }
  await refreshJobs();
}

initialize();
