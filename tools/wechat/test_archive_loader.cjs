const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, 'project/tools/load-wechat-archive.js'), 'utf8');
const archive = { folder: 'unity-archive-test', length: 23, chunkSize: 2 };
const expected = Uint8Array.from({length: archive.length}, (_, i) => i + 1);
const cdn = 'https://assets.test/webgl';
const chunkURL = index => cdn + '/' + archive.folder + '/' + index;
const chunkIndex = url => Number(url.split('/').pop());
const data = index => expected.slice(index * 2, index * 2 + 2).buffer;

function setup({nativeSdkDependency = false, addSdkPreloadDependency = false, cached = new Set([8]),
                settings = archive} = {}) {
    let archiveMounted;
    const mounted = new Promise(resolve => { archiveMounted = resolve; });
    const state = {
        raw: [], disk: [], xhr: [], modals: [], mounted: [], active: 0, peak: 0,
        failIndex: null, brokenDisk: false, previousRuns: 0, starts: 0, mainCalls: 0,
        bootFiles: [], dependencies: new Set(), dependencyCount: 0, sdkRegistrations: 0, modalChoice: () => false,
    };
    const config = { DATA_CDN: cdn + '/', preloadDataList: ['https://assets.test/other'] };
    const unity = {
        isCacheableFile(url) { return url.endsWith('.bundle'); },
        UnityModule(module) {
            state.starts++;
            let resolve;
            const ready = new Promise(done => { resolve = done; });
            let wasmReady = false;
            function run() {
                if (!wasmReady || state.dependencyCount !== 0) return;
                for (const action of module.preRun) action(module);
                state.mainCalls++;
                resolve(module);
            }
            // Mirror the synchronous FS and runtime-method exports of the generated Unity framework.
            unity.FS = {createDataFile(_root, name, bytes) {
                if (name === 'data.unity3d') {
                    state.mounted.push(Array.from(bytes));
                    archiveMounted();
                }
                else state.bootFiles.push(name);
            }};
            module.FS_createDataFile = (...args) => unity.FS.createDataFile(...args);
            module.addRunDependency = key => {
                assert.equal(state.dependencies.has(key), false);
                state.dependencies.add(key);
                state.dependencyCount++;
                if (key === 'wasm-preloadAssets') state.sdkRegistrations++;
            };
            module.removeRunDependency = key => {
                assert.equal(state.dependencies.delete(key), true);
                state.dependencyCount--;
                run();
            };
            if (nativeSdkDependency) module.addRunDependency('wasm-preloadAssets');
            setImmediate(() => { wasmReady = true; run(); });
            return ready;
        },
        UnityLoader: {UnityCache: {XMLHttpRequest: class {
            open(_method, url) { this.index = chunkIndex(url); }
            send() {
                state.xhr.push(this.index);
                state.active++;
                state.peak = Math.max(state.active, state.peak);
                setImmediate(() => {
                    state.active--;
                    if (this.index === state.failIndex) return this.onerror(new Error('offline'));
                    this.status = 200;
                    this.response = data(this.index);
                    cached.add(this.index);
                    this.onload();
                });
            }
        }}},
    };
    const manager = { getCachePath: url => cached.has(chunkIndex(url)) ? 'cache/' + chunkIndex(url) : '' };
    const wx = {
        request({url, success, fail}) {
            const index = chunkIndex(url);
            state.raw.push(index);
            state.active++;
            state.peak = Math.max(state.active, state.peak);
            setTimeout(() => {
                state.active--;
                if (index === state.failIndex) fail(new Error('offline'));
                else success({statusCode: 200, data: data(index)});
            }, index % 4 === 0 ? 5 : 0);
        },
        getFileSystemManager() {
            return {readFile({filePath, success}) {
                state.disk.push(filePath);
                setImmediate(() => success({data: state.brokenDisk ? new ArrayBuffer(0) : data(chunkIndex(filePath))}));
            }};
        },
        showModal(modal) {
            state.modals.push(modal);
            setImmediate(() => modal.success({confirm: state.modalChoice()}));
        },
    };
    const module = {
        preRun: () => { state.previousRuns++; },
    };
    vm.runInNewContext(source.replace('__SETTINGS__', JSON.stringify({...settings, addSdkPreloadDependency})), {
        GameGlobal: { unityNamespace: unity, managerConfig: config, manager }, wx,
    });
    unity.UnityModule.configureArchivePreload(config);
    return {config, module, state, unity, mounted};
}

for (const nativeSdkDependency of [false, true]) {
    for (const sdkFirst of [false, true]) {
        const provider = nativeSdkDependency ? 'framework' : 'adapter';
        const order = sdkFirst ? 'SDK first' : 'archive first';
        test(`pairs SDK bootstrap and archive dependencies exactly once (${provider}, ${order})`, async () => {
            const {module, state, unity, mounted} = setup({
                nativeSdkDependency,
                addSdkPreloadDependency: !nativeSdkDependency,
            });
            const ready = unity.UnityModule(module);
            assert.equal(unity.UnityModule(module), ready);
            assert.equal(state.dependencyCount, 2);
            assert.equal(state.sdkRegistrations, 1);
            function finishSdkBootstrap() {
                unity.FS.createDataFile('/', 'boot.config', new Uint8Array(1), true, true, true);
                module.removeRunDependency('wasm-preloadAssets');
            }
            if (sdkFirst) {
                finishSdkBootstrap();
                assert.equal(state.dependencyCount, 1);
                assert.equal(state.mainCalls, 0);
                await mounted;
            } else {
                await mounted;
                assert.equal(state.dependencyCount, 1);
                assert.equal(state.mainCalls, 0);
                finishSdkBootstrap();
            }
            assert.equal(await ready, module);
            assert.equal(state.dependencyCount, 0);
            assert.equal(state.mainCalls, 1);
            assert.deepEqual(state.mounted, [Array.from(expected)]);
        });
    }
}

test('prioritizes four full chunks and assembles concurrent SDK responses in order', async () => {
    const {config, module, state, unity} = setup();
    unity.UnityModule.configureArchivePreload(config);
    assert.deepEqual(Array.from(config.preloadDataList), [...[7, 8, 9, 10].map(chunkURL), 'https://assets.test/other']);
    assert.equal(unity.isCacheableFile(chunkURL(0)), true);
    assert.equal(unity.isCacheableFile(chunkURL(8)), true);
    assert.equal(unity.isCacheableFile('asset.bundle'), true);
    const first = unity.UnityModule(module);
    // UnityPlugin calls processRawData in this same stack, without awaiting the factory.
    unity.FS.createDataFile('/', 'boot.config', new Uint8Array(1), true, true, true);
    assert.deepEqual(state.bootFiles, ['boot.config']);
    assert.equal(state.dependencies.size, 1);
    assert.equal(state.mainCalls, 0);
    assert.equal(unity.UnityModule(module), first);
    assert.equal(await first, module);
    assert.equal(state.starts, 1);
    assert.equal(state.mainCalls, 1);
    assert.equal(state.dependencies.size, 0);
    assert.equal(state.previousRuns, 1);
    assert.equal(state.peak, 6);
    assert.deepEqual(state.mounted, [Array.from(expected)]);
    assert.deepEqual(state.disk, ['cache/8']);
    assert.deepEqual(state.xhr, [0, 1, 2, 3, 4, 5, 6, 7, 9, 10, 11]);
    assert.deepEqual(state.raw, []);
});

test('starts early reads before module creation and hands them off without duplicate requests', async () => {
    const {config, module, state, unity} = setup({cached: new Set()});
    unity.UnityModule.warmArchive(config);
    unity.UnityModule.warmArchive(config);
    assert.equal(state.starts, 0);
    assert.deepEqual(state.xhr, [0, 1]);
    await unity.UnityModule(module);
    assert.equal(new Set(state.xhr).size, 12);
    assert.equal(state.xhr.length, 12);
    assert.equal(state.peak, 6);
    assert.deepEqual(state.mounted, [Array.from(expected)]);
});

test('manual retry keeps completed chunks without re-reading them', async () => {
    const {module, state, unity} = setup({cached: new Set()});
    state.failIndex = 9;
    state.modalChoice = () => {
        state.failIndex = null;
        return true;
    };
    await unity.UnityModule(module);
    assert.equal(state.xhr.filter(index => index === 9).length, 2);
    assert.deepEqual(state.disk, []);
    assert.deepEqual(state.mounted, [Array.from(expected)]);
});

test('a fresh launch reuses intact chunks saved by a previous launch', async () => {
    const cached = new Set();
    const cold = setup({cached});
    await cold.unity.UnityModule(cold.module);
    const warm = setup({cached});
    await warm.unity.UnityModule(warm.module);
    assert.deepEqual(warm.state.mounted, [Array.from(expected)]);
    assert.equal(warm.state.disk.length, 12);
    assert.deepEqual(warm.state.raw, []);
    assert.deepEqual(warm.state.xhr, []);
});

test('production archive leaves disk space for the rest of the game', () => {
    const {unity, config} = setup({settings: {...archive, length: 202663534, chunkSize: 2097152}});
    assert.equal(unity.isCacheableFile(chunkURL(63)), true);
    assert.equal(unity.isCacheableFile(chunkURL(64)), false);
    assert.equal(unity.isCacheableFile('https://assets.test/old-archive/0'), false);
    assert.deepEqual(Array.from(config.preloadDataList).slice(0, 4), [60, 61, 62, 63].map(chunkURL));
});

test('falls back on truncated cache entries and when the SDK cache request is unavailable', async () => {
    const {module, state, unity} = setup();
    state.brokenDisk = true;
    delete unity.UnityLoader;
    await unity.UnityModule(module);
    assert.deepEqual(state.mounted, [Array.from(expected)]);
    assert.deepEqual(state.raw.sort((a, b) => a - b), Array.from({length: 12}, (_, i) => i));
});

test('drains in-flight requests on permanent failure and allows another launch', async () => {
    const {module, state, unity} = setup();
    state.failIndex = 0;
    await assert.rejects(unity.UnityModule(module), /offline/);
    assert.equal(state.active, 0);
    assert.equal(state.starts, 1);
    assert.equal(state.mainCalls, 0);
    assert.equal(state.dependencies.size, 1);
    assert.equal(state.modals.length, 1);
    assert.equal(state.raw.filter(i => i === 0).length, 1);
    assert.equal(state.xhr.filter(i => i === 0).length, 1);
    state.failIndex = null;
    await unity.UnityModule(module);
    assert.equal(state.starts, 1);
    assert.equal(state.mainCalls, 1);
    assert.deepEqual(state.mounted, [Array.from(expected)]);
});

test('retry from the native dialog resumes the same engine when the SDK ignores the promise', async () => {
    const {module, state, unity} = setup();
    state.failIndex = 0;
    state.modalChoice = () => {
        state.failIndex = null;
        return true;
    };
    unity.UnityModule(module);
    await unity.UnityModule(module);
    assert.equal(state.starts, 1);
    assert.equal(state.modals.length, 1);
    assert.equal(state.mainCalls, 1);
    assert.deepEqual(state.mounted, [Array.from(expected)]);
});
