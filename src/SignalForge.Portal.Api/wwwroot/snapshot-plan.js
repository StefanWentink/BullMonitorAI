(() => {
  const form = document.getElementById('snapshot-form');
  const button = document.getElementById('snapshot-button');
  const result = document.getElementById('snapshot-result');
  let inputVersion = 0;

  function currentScope() {
    return {
      source: document.getElementById('snapshot-source').value,
      dataset: document.getElementById('snapshot-dataset').value,
      entity: document.getElementById('snapshot-entity').value,
      scope: document.getElementById('snapshot-scope').value
    };
  }

  function showDecision(decision) {
    const action = document.createElement('p');
    const reason = document.createElement('p');
    const next = document.createElement('p');
    action.textContent = `Decision: ${decision.action}`;
    reason.textContent = `Reason: ${decision.reason}`;
    next.textContent = decision.nextEligibleAt
      ? `Next eligible time: ${new Date(decision.nextEligibleAt).toLocaleString()}`
      : 'Next eligible time: not specified';
    result.replaceChildren(action, reason, next);
  }

  form.addEventListener('input', () => {
    inputVersion++;
    result.replaceChildren();
  });

  form.addEventListener('submit', async event => {
    event.preventDefault();
    if (!form.reportValidity() || button.disabled) return;
    const version = inputVersion;
    const scope = currentScope();
    button.disabled = true;
    result.textContent = 'Checking local coverage...';
    try {
      const response = await fetch('/api/sync/snapshot-plan', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ scopes: [scope] })
      });
      if (!response.ok) {
        const problem = await response.json();
        const messages = problem.errors ? Object.values(problem.errors).flat() : [problem.title ?? `HTTP ${response.status}`];
        throw new Error(messages.join(' '));
      }
      const plan = await response.json();
      if (version !== inputVersion) return;
      if (!Array.isArray(plan.decisions) || plan.decisions.length !== 1 ||
          typeof plan.decisions[0]?.action !== 'string' || typeof plan.decisions[0]?.reason !== 'string') {
        throw new Error('The server returned an invalid snapshot plan.');
      }
      showDecision(plan.decisions[0]);
    } catch (error) {
      if (version === inputVersion) result.textContent = `Could not check local coverage: ${error.message}`;
      console.error('Failed to check snapshot coverage', error);
    } finally {
      button.disabled = false;
    }
  });
})();
