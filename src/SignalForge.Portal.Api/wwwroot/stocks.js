(() => {
  const status = document.getElementById('reference-status');
  const container = document.getElementById('securities');

  function addText(parent, tag, text) {
    const element = document.createElement(tag);
    element.textContent = text;
    parent.append(element);
    return element;
  }

  function evidenceDetails(item) {
    return `Source: ${item.source}; observed: ${item.observedAt}; effective: ${item.effectiveFrom ?? 'unknown'} to ${item.effectiveThrough ?? 'unknown'}; review: ${item.reviewStatus}`;
  }

  function renderSecurity(security) {
    const article = document.createElement('article');
    addText(article, 'h3', security.securityType);
    addText(article, 'p', `Security ID: ${security.id}`);
    addText(article, 'h4', 'Listing evidence');
    if (!security.listings.length) addText(article, 'p', 'No listing evidence.');
    for (const listing of security.listings) {
      addText(article, 'p', `${listing.ticker} (${listing.exchange}) — ${evidenceDetails(listing)}`);
    }
    addText(article, 'h4', 'Issuer evidence');
    if (!security.issuers.length) addText(article, 'p', 'No issuer evidence.');
    for (const issuer of security.issuers) {
      addText(article, 'p', `${issuer.name} — ${evidenceDetails(issuer)}`);
      if (!issuer.classifications.length) addText(article, 'p', 'No classification evidence.');
      for (const classification of issuer.classifications) {
        const hierarchy = classification.parentName ? `${classification.parentName} / ${classification.name}` : classification.name;
        addText(article, 'p', `${classification.scheme} ${classification.version}: ${hierarchy} (${classification.code}) — ${evidenceDetails(classification)}`);
      }
    }
    return article;
  }

  async function load() {
    try {
      const response = await fetch('/api/reference/securities');
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      const page = await response.json();
      if (!Array.isArray(page.securities) || typeof page.hasMore !== 'boolean') throw new Error('Invalid reference response.');
      container.replaceChildren(...page.securities.map(renderSecurity));
      status.textContent = page.securities.length
        ? page.hasMore ? 'Showing the first 50 securities; additional records are not shown.' : `Showing ${page.securities.length} securities.`
        : 'No securities have been imported yet.';
    } catch (error) {
      container.replaceChildren();
      status.textContent = `Could not load reference data: ${error.message}`;
      console.error('Failed to load reference data', error);
    }
  }

  load();
})();
