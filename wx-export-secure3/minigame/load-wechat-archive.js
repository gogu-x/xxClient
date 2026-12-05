const archive = {"folder": "unity-archive-1701b4b419d8ae8a", "length": 245977346, "chunkSize": 2097152};
const unity = GameGlobal.unityNamespace;
const createModule = unity.UnityModule;

function readChunk(url, length) {
    return new Promise((resolve, reject) => wx.request({
        url,
        responseType: 'arraybuffer',
        success(result) {
            if (result.statusCode === 200 && result.data.byteLength === length) resolve(new Uint8Array(result.data));
            else reject(new Error('Incomplete Unity asset chunk: ' + url));
        },
        fail: reject,
    }));
}

async function loadArchive() {
    const bytes = new Uint8Array(archive.length);
    const root = GameGlobal.managerConfig.DATA_CDN.replace(/\/$/, '') + '/' + archive.folder;
    for (let offset = 0, i = 0; offset < bytes.length; offset += archive.chunkSize, i++) {
        const length = Math.min(archive.chunkSize, bytes.length - offset);
        bytes.set(await readChunk(root + '/' + i, length), offset);
    }
    return bytes;
}

async function initialize(module) {
    let bytes;
    try {
        bytes = await loadArchive();
    } catch (error) {
        wx.showModal({title: '游戏资源加载失败', content: '请检查资源服务后重新进入游戏。', showCancel: false});
        throw error;
    }
    const previous = module.preRun;
    module.preRun = [].concat(previous || [], () => {
        module.FS_createDataFile('/', 'data.unity3d', bytes, true, true, true);
        bytes = null;
    });
    return createModule(module);
}

// The plugin can ask for the engine again while its first asynchronous launch is pending.
let startup;
unity.UnityModule = function (module) {
    if (!startup) startup = initialize(module);
    return startup;
};
