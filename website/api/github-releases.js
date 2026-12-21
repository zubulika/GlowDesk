const releasesApiUrl = 'https://api.github.com/repos/zubulika/GlowDesk/releases?per_page=10&page=1';
const cacheControl = 'public, s-maxage=60, stale-while-revalidate=60';

module.exports = async function handler(request, response) {
  if (request.method !== 'GET') {
    response.statusCode = 405;
    response.setHeader('Allow', 'GET');
    response.setHeader('Cache-Control', 'no-store');
    response.setHeader('Content-Type', 'application/json; charset=utf-8');
    return response.end(JSON.stringify({ error: 'Method not allowed' }));
  }

  const token = process.env.GITHUB_TOKEN;
  if (!token) {
    response.statusCode = 503;
    response.setHeader('Cache-Control', 'no-store');
    response.setHeader('Content-Type', 'application/json; charset=utf-8');
    return response.end(JSON.stringify({ error: 'Release metadata service is not configured' }));
  }

  try {
    const upstream = await fetch(releasesApiUrl, {
      headers: {
        Accept: 'application/vnd.github+json',
        Authorization: `Bearer ${token}`,
        'X-GitHub-Api-Version': '2022-11-28'
      },
      signal: AbortSignal.timeout(10000)
    });
    const body = await upstream.text();

    response.statusCode = upstream.status;
    response.setHeader('Content-Type', upstream.headers.get('content-type') || 'application/json; charset=utf-8');
    response.setHeader('Cache-Control', upstream.ok ? cacheControl : 'no-store');
    return response.end(body);
  } catch {
    response.statusCode = 502;
    response.setHeader('Cache-Control', 'no-store');
    response.setHeader('Content-Type', 'application/json; charset=utf-8');
    return response.end(JSON.stringify({ error: 'GitHub release metadata is temporarily unavailable' }));
  }
};