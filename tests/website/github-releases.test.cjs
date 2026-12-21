const assert = require('node:assert/strict');
const test = require('node:test');
const handler = require('../../website/api/github-releases.js');

function createResponse() {
  return {
    headers: {},
    statusCode: 200,
    body: undefined,
    setHeader(name, value) {
      this.headers[name.toLowerCase()] = value;
    },
    end(body) {
      this.body = body;
    }
  };
}

test('rejects non-GET requests without contacting GitHub', async () => {
  const response = createResponse();
  const originalFetch = global.fetch;
  global.fetch = async () => {
    throw new Error('fetch should not be called');
  };

  try {
    await handler({ method: 'POST' }, response);
    assert.equal(response.statusCode, 405);
    assert.equal(response.headers.allow, 'GET');
    assert.equal(JSON.parse(response.body).error, 'Method not allowed');
  } finally {
    global.fetch = originalFetch;
  }
});

test('requires a server-side GitHub token', async () => {
  const response = createResponse();
  const originalToken = process.env.GITHUB_TOKEN;
  const originalFetch = global.fetch;
  delete process.env.GITHUB_TOKEN;
  global.fetch = async () => {
    throw new Error('fetch should not be called');
  };

  try {
    await handler({ method: 'GET' }, response);
    assert.equal(response.statusCode, 503);
    assert.equal(response.headers['cache-control'], 'no-store');
    assert.equal(JSON.parse(response.body).error, 'Release metadata service is not configured');
  } finally {
    if (originalToken === undefined) delete process.env.GITHUB_TOKEN;
    else process.env.GITHUB_TOKEN = originalToken;
    global.fetch = originalFetch;
  }
});

test('uses the server token for the fixed GitHub API route and caches public metadata', async () => {
  const response = createResponse();
  const originalToken = process.env.GITHUB_TOKEN;
  const originalFetch = global.fetch;
  const token = 'test-only-secret';
  let requestUrl;
  let requestOptions;
  process.env.GITHUB_TOKEN = token;
  global.fetch = async (url, options) => {
    requestUrl = url;
    requestOptions = options;
    return {
      ok: true,
      status: 200,
      headers: { get: () => 'application/json' },
      text: async () => '[{"tag_name":"v0.1.1"}]'
    };
  };

  try {
    await handler({ method: 'GET' }, response);
    assert.equal(requestUrl, 'https://api.github.com/repos/zubulika/GlowDesk/releases?per_page=10&page=1');
    assert.equal(requestOptions.headers.Authorization, `Bearer ${token}`);
    assert.equal(response.statusCode, 200);
    assert.equal(response.headers['cache-control'], 'public, s-maxage=60, stale-while-revalidate=60');
    assert.equal(response.body, '[{"tag_name":"v0.1.1"}]');
    assert.doesNotMatch(response.body, new RegExp(token));
  } finally {
    if (originalToken === undefined) delete process.env.GITHUB_TOKEN;
    else process.env.GITHUB_TOKEN = originalToken;
    global.fetch = originalFetch;
  }
});

test('does not cache upstream errors and hides network failure details', async () => {
  const originalToken = process.env.GITHUB_TOKEN;
  const originalFetch = global.fetch;
  process.env.GITHUB_TOKEN = 'test-only-secret';

  try {
    const upstreamError = createResponse();
    global.fetch = async () => ({
      ok: false,
      status: 403,
      headers: { get: () => 'application/json' },
      text: async () => '{"message":"rate limited"}'
    });
    await handler({ method: 'GET' }, upstreamError);
    assert.equal(upstreamError.statusCode, 403);
    assert.equal(upstreamError.headers['cache-control'], 'no-store');

    const networkError = createResponse();
    global.fetch = async () => {
      throw new Error('private upstream details');
    };
    await handler({ method: 'GET' }, networkError);
    assert.equal(networkError.statusCode, 502);
    assert.equal(networkError.headers['cache-control'], 'no-store');
    assert.doesNotMatch(networkError.body, /private upstream details|test-only-secret/);
  } finally {
    if (originalToken === undefined) delete process.env.GITHUB_TOKEN;
    else process.env.GITHUB_TOKEN = originalToken;
    global.fetch = originalFetch;
  }
});