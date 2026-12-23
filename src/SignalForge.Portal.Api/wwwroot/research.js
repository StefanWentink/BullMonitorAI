async function loadResearchTracks() {
  const status = document.getElementById('status');
  const tracks = document.getElementById('tracks');

  try {
    const response = await fetch('/api/research/tracks');
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    const results = await response.json();
    if (!Array.isArray(results)) throw new Error('Unexpected response');

    for (const track of results) {
      const article = document.createElement('article');
      const title = document.createElement('h3');
      title.textContent = track.name;
      article.append(title);
      for (const [label, value] of [['Purpose', track.purpose], ['Evidence', track.evidence], ['Limitations', track.limitations]]) {
        const paragraph = document.createElement('p');
        const heading = document.createElement('strong');
        heading.textContent = `${label}: `;
        paragraph.append(heading, document.createTextNode(value));
        article.append(paragraph);
      }
      const link = document.createElement('a');
      link.href = track.sourceUrl;
      link.textContent = 'Official source';
      article.append(link);
      tracks.append(article);
    }
    status.textContent = results.length ? 'Research notes loaded. Provider access has not been verified.' : 'No research tracks are available.';
  } catch (error) {
    status.textContent = 'Could not load research tracks. Please try again later.';
    console.error('Failed to load research tracks', error);
  }
}

loadResearchTracks();
