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

function setup({nativeSdkDependency = false, addSdkPreloadDependency = false} = {}) {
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
                setImmediate(() => {
                    this.status = 200;
                    this.response = data(this.index);
                    this.onload();
                });
            }
        }}},
    };
    const manager = { getCachePath: url => chunkIndex(url) === 8 ? 'cache/8' : '' };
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
                setImmediate(() => success({data: state.brokenDisk ? new ArrayBuffer(0) : data(8)}));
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
    vm.runInNewContext(source.replace('__SETTINGS__', JSON.stringify({...archive, addSdkPreloadDependency})), {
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

test('registers only three archive chunks, uses SDK cache and assembles concurrent responses in order', async () => {
    const {config, module, state, unity} = setup();
    unity.UnityModule.configureArchivePreload(config);
    assert.deepEqual(Array.from(config.preloadDataList), ['https://assets.test/other', ...[8, 9, 10].map(chunkURL)]);
    assert.equal(unity.isCacheableFile(chunkURL(0)), false);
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
    assert.equal(state.peak, 4);
    assert.deepEqual(state.mounted, [Array.from(expected)]);
    assert.deepEqual(state.disk, ['cache/8']);
    assert.deepEqual(state.xhr, [9, 10]);
    assert.deepEqual(state.raw.sort((a, b) => a - b), [0, 1, 2, 3, 4, 5, 6, 7, 11]);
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
    assert.equal(state.raw.filter(i => i === 0).length, 2);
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
