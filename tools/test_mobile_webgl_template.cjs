const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const test = require('node:test');

test('split data retries a truncated part and streams the original bytes in order', async () => {
  const manifest = {file: 'Build/test.data.unityweb', bytes: 5, partBytes: 3, parts: 2};
  let firstAttempts = 0;
  const window = {fetch: async url => {
    if (url.endsWith('.part000')) return new Response(new Uint8Array(++firstAttempts === 1 ? [1] : [1, 2, 3]));
    if (url.endsWith('.part001')) return new Response(new Uint8Array([4, 5]));
    return new Response('normal request');
  }};
  const baseURI = 'http://static.example/game/';
  const loader = fs.readFileSync(path.join(__dirname, 'web_split_data.js'), 'utf8');
  vm.runInNewContext(loader.replace('__DATA_PARTS__', JSON.stringify(manifest)), {
    window, document: {baseURI}, URL, Request, Response, ReadableStream, Uint8Array
  });
  const response = await window.fetch(manifest.file);
  assert.equal(response.headers.get('content-length'), '5');
  assert.deepEqual([...new Uint8Array(await response.arrayBuffer())], [1, 2, 3, 4, 5]);
  assert.equal(firstAttempts, 2);
  assert.equal(await (await window.fetch('StreamingAssets/test.bundle')).text(), 'normal request');
});

const html = fs.readFileSync(path.join(__dirname,
  '../Assets/WebGLTemplates/MobilePortrait/index.html'), 'utf8');
const source = html.match(/<script>([\s\S]*?)<\/script>/)[1]
  .replace(/#if[^\n]*\n[\s\S]*?#endif/g, '');

function load(mobile, width, height, dpr) {
  const viewport = { width, height };
  let writes = 0;
  const canvas = { getBoundingClientRect: () => viewport };
  for (const name of ['width', 'height']) {
    let value = 0;
    Object.defineProperty(canvas, name, {
      get: () => value,
      set: next => { value = next; writes++; }
    });
  }
  const elements = Object.fromEntries(['loading-screen', 'progress-bar', 'loading-status']
    .map(id => [id, { style: {}, textContent: '', remove() {} }]));
  const events = {};
  const state = { canvas, viewport, elements, events, writes: () => writes };
  const window = {
    devicePixelRatio: dpr,
    matchMedia: () => ({ matches: mobile }),
    addEventListener: (name, fn) => { events[name] = fn; },
    visualViewport: { addEventListener: (name, fn) => { events['visual-' + name] = fn; } },
    setTimeout() {}
  };
  const document = {
    querySelector: id => id === '#unity-canvas' ? canvas : elements[id.slice(1)],
    createElement: () => ({}),
    body: { appendChild: script => { state.script = script; } }
  };
  vm.runInNewContext(source, {
    window, document, console: { error() {}, warn() {} },
    createUnityInstance: (_canvas, config, progress) => {
      state.config = config;
      state.progress = progress;
      return Promise.resolve({});
    }
  });
  state.script.onload();
  return state;
}

test('phone and iPad drawing buffers stay within the mobile budget after rotation', () => {
  for (const [width, height, dpr] of [[390, 844, 3], [1024, 1366, 2]]) {
    const state = load(true, width, height, dpr);
    for (const [w, h] of [[width, height], [height, width]]) {
      Object.assign(state.viewport, { width: w, height: h });
      state.events.resize();
      assert.ok(state.canvas.width <= 720 && state.canvas.height <= 1280);
      assert.ok(Math.abs(state.canvas.width / state.canvas.height - w / h) < 0.01);
      const writes = state.writes();
      state.events['visual-resize']();
      assert.equal(state.writes(), writes, 'unchanged size must not reset the canvas');
    }
    assert.equal(state.config.matchWebGLToCanvasSize, false);
  }
});

test('desktop uses a larger bounded buffer and loading errors remain visible', () => {
  const state = load(false, 1080, 1920, 2);
  assert.equal(state.canvas.width, 1080);
  assert.equal(state.canvas.height, 1920);
  state.progress(0.9);
  assert.match(state.elements['loading-status'].textContent, /初始化/);
  state.config.showBanner('test failure', 'error');
  assert.equal(state.elements['loading-status'].textContent, 'test failure');
});
