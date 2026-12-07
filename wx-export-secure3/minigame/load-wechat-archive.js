const archive = {"folder": "unity-archive-d6e8bca931629e08", "length": 123234007, "chunkSize": 2097152, "addSdkPreloadDependency": true};
const unity = GameGlobal.unityNamespace;
const createModule = unity.UnityModule;
const chunkCount = Math.ceil(archive.length / archive.chunkSize);
const parallelRequests = 6;
// Share the SDK's disk quota with textures and other game files. A bounded set
// avoids evicting the start of the archive while downloading its final chunks.
const cacheMiB = Math.min(128, Math.floor((unity.maxStorage ?? 200) * 0.64));
const cacheCount = Math.min(chunkCount, Math.floor(cacheMiB * 1024 * 1024 / archive.chunkSize));
const cachePaths = Array.from({length: cacheCount}, (_, i) => '/' + archive.folder + '/' + i);
const cachePathSet = new Set(cachePaths);
// Preload full-sized chunks that the loader's forward pass will reach later.
const fullChunks = Math.min(cacheCount, Math.floor(archive.length / archive.chunkSize));
const preloadPaths = cachePaths.slice(Math.max(0, fullChunks - 4), fullChunks || cacheCount);

function archiveRoot(cdn) {
    return cdn.replace(/\/$/, '') + '/' + archive.folder;
}

function chunkLength(index) {
    return Math.min(archive.chunkSize, archive.length - index * archive.chunkSize);
}

function checkedData(data, length, url) {
    if (!data || data.byteLength !== length) throw new Error('Incomplete Unity asset chunk: ' + url);
    return new Uint8Array(data);
}

function readChunk(url) {
    return new Promise((resolve, reject) => wx.request({
        url,
        responseType: 'arraybuffer',
        success(result) {
            if (result.statusCode === 200) resolve(result.data);
            else reject(new Error('Unity asset request failed (' + result.statusCode + '): ' + url));
        },
        fail: reject,
    }));
}

function readCachedChunk(url) {
    const manager = GameGlobal.manager;
    const path = manager && manager.getCachePath && manager.getCachePath(url);
    if (path) {
        return new Promise((resolve, reject) => wx.getFileSystemManager().readFile({
            filePath: path,
            success: result => resolve(result.data),
            fail: reject,
        }));
    }
    // Use the same cache-aware request as the SDK texture loader for pending preloads.
    const cache = unity.UnityLoader && unity.UnityLoader.UnityCache;
    if (!cache || !cache.XMLHttpRequest) return readChunk(url);
    return new Promise((resolve, reject) => {
        const request = new cache.XMLHttpRequest();
        request.open('GET', url, true);
        request.responseType = 'arraybuffer';
        request.onload = () => {
            if (request.status === 200) resolve(request.response);
            else reject(new Error('Unity cached request failed (' + request.status + '): ' + url));
        };
        request.onerror = request.onabort = request.ontimeout = reject;
        request.send();
    });
}

async function readArchiveChunk(url, length, cacheable) {
    try {
        const data = cacheable ? await readCachedChunk(url) : await readChunk(url);
        return checkedData(data, length, url);
    } catch (error) {
        // A stale cache entry, truncated response or temporary request failure gets a fresh request.
        return checkedData(await readChunk(url), length, url);
    }
}

// Start two early reads after the SDK installs its cache. Its four preloads target
// the tail of the archive. Hand off the same promises when Unity starts mounting.
const earlyReads = new Map();

function warmArchive(config) {
    if (engine || earlyReads.size || !GameGlobal.manager || !unity.UnityLoader?.UnityCache?.XMLHttpRequest) return;
    if (!/^https?:\/\//i.test(config.DATA_CDN)) return;
    const root = archiveRoot(config.DATA_CDN);
    for (let index = 0; index < Math.min(2, cacheCount); index++) {
        const url = root + '/' + index;
        if ((config.preloadDataList || []).includes(url)) continue;
        // A preload failure is retried by the regular loader.
        earlyReads.set(url, readCachedChunk(url)
            .then(data => checkedData(data, chunkLength(index), url)).catch(() => null));
    }
}

async function loadArchive(bytes, completed) {
    const root = archiveRoot(GameGlobal.managerConfig.DATA_CDN);
    let next = 0;
    let failure;

    async function copyChunks() {
        while (!failure && next < chunkCount) {
            const index = next++;
            if (completed[index]) continue;
            const url = root + '/' + index;
            const length = chunkLength(index);
            try {
                const early = earlyReads.get(url);
                earlyReads.delete(url);
                const data = (early && await early) || await readArchiveChunk(url, length, index < cacheCount);
                bytes.set(data, index * archive.chunkSize);
                completed[index] = 1;
            } catch (error) {
                failure = error || new Error('Could not download Unity asset chunk: ' + url);
            }
        }
    }
    // Drain outstanding writes before retrying the missing chunks in this buffer.
    await Promise.all(Array.from({length: Math.min(parallelRequests, chunkCount)}, copyChunks));
    earlyReads.clear();
    if (failure) throw failure;
}

const archiveDependency = 'wechat-unity-archive';
let engine;
let startup;

async function mountArchive(module) {
    const bytes = new Uint8Array(archive.length);
    const completed = new Uint8Array(chunkCount);
    while (true) {
        try {
            await loadArchive(bytes, completed);
            break;
        } catch (error) {
            const retry = await new Promise(resolve => wx.showModal({
                title: '游戏资源加载失败',
                content: '请检查网络连接后重试。',
                confirmText: '重试',
                success: result => resolve(result.confirm),
                fail: () => resolve(false),
            }));
            if (!retry) {
                startup = null;
                throw error;
            }
        }
    }
    module.FS_createDataFile('/', 'data.unity3d', bytes, true, true, true);
    module.removeRunDependency(archiveDependency);
}

unity.UnityModule = function (module) {
    if (startup) return startup;
    if (!engine) {
        if (typeof module.preRun === 'function') module.preRun = [module.preRun];
        // The plugin writes its bootstrap into unity.FS immediately after this factory returns.
        // Emscripten publishes FS and the dependency methods before its first await.
        const ready = createModule(module);
        // UnityPlugin releases this separately when the SDK bootstrap is mounted.
        if (archive.addSdkPreloadDependency) module.addRunDependency('wasm-preloadAssets');
        module.addRunDependency(archiveDependency);
        engine = {module, ready};
    }
    startup = Promise.all([engine.ready, mountArchive(engine.module)]).then(([ready]) => ready);
    // UnityPlugin also calls this factory without awaiting it.
    startup.catch(error => console.error('Unity startup failed', error));
    return startup;
};

unity.UnityModule.warmArchive = warmArchive;

// Let the SDK download a small part of the archive while compiling Wasm. Full URLs
// are required because relative entries are implicitly rooted at StreamingAssets.
unity.UnityModule.configureArchivePreload = function (config) {
    if (!/^https?:\/\//i.test(config.DATA_CDN)) return;
    const cdn = config.DATA_CDN.replace(/\/$/, '');
    const configured = (config.preloadDataList || []).filter(Boolean);
    config.preloadDataList = Array.from(new Set([...preloadPaths.map(path => cdn + path), ...configured]));
};

const originalCacheRule = unity.isCacheableFile;
unity.isCacheableFile = function (path) {
    const start = path.lastIndexOf('/' + archive.folder + '/');
    return (start >= 0 && cachePathSet.has(path.slice(start))) || originalCacheRule.call(this, path);
};
