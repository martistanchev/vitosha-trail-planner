// local fixtures only with ?demo=1
const apiBase = new URLSearchParams(window.location.search).get('demo') === '1' ? '' : '/api';
