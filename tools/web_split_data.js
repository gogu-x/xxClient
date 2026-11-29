// Serve Unity's data request from immutable static parts. Unity still receives
// the original gzip stream, with its original size and download progress.
(() => {
  const {file, bytes, partBytes, parts} = __DATA_PARTS__;
  const url = new URL(file, document.baseURI).href;
  const fetchFile = window.fetch.bind(window);
  window.fetch = (input, options) => {
    const requestUrl = input instanceof Request ? input.url : new URL(input, document.baseURI).href;
    const method = (options?.method || (input instanceof Request && input.method) || 'GET').toUpperCase();
    if (requestUrl !== url || (method !== 'GET' && method !== 'HEAD')) return fetchFile(input, options);
    const headers = {'Content-Type': 'application/octet-stream', 'Content-Length': String(bytes), ETag: '"' + file + '"'};
    const signal = options?.signal || (input instanceof Request ? input.signal : undefined);
    let index = 0;
    const body = method === 'HEAD' ? null : new ReadableStream({
      async pull(controller) {
        const path = url + '.part' + String(index).padStart(3, '0');
        const expected = Math.min(partBytes, bytes - index * partBytes);
        for (let attempt = 0; ; attempt++) {
          try {
            const response = await fetchFile(path, {signal, cache: attempt ? 'reload' : 'default'});
            if (!response.ok) throw new Error('HTTP ' + response.status);
            const data = new Uint8Array(await response.arrayBuffer());
            if (data.length !== expected) throw new Error('incomplete file');
            controller.enqueue(data);
            if (++index === parts) controller.close();
            return;
          } catch (error) {
            if (signal?.aborted || attempt >= 2) throw new Error(path + ': ' + error.message);
          }
        }
      }
    });
    return Promise.resolve(new Response(body, {status: 200, headers}));
  };
})();
