mergeInto(LibraryManager.library, {
    GetWeChatGameplayBaseUrl__deps: ['$stringToNewUTF8'],
    GetWeChatGameplayBaseUrl: function () {
        var config = typeof GameGlobal !== 'undefined' && GameGlobal.managerConfig;
        return stringToNewUTF8(config && config.DATA_CDN ? config.DATA_CDN.replace(/\/$/, '') + '/StreamingAssets/gameplay' : '');
    }
});
