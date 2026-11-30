module.exports = {
	originalWasmMd5: "55e7ae84942873934e0ae5b151846f12",
    wasmTableSize: 214308,
    wasmSplitVersion: 1795575580306,
    subJsUrl: "",
    usingWasmH5: true, 
    enableWasmCollect: true,
    enableWasmSplit: true,
    globalVarList: [{"name":"global0","type":"i32","mutable":true}],
    wasmCollectAPIVer: "v4",

    ANDROID_CODE_FILE_MD5: "164a4abee3f7c7a32e7fcf3b5f5a9125",
    ANDROID_SUB_CODE_FILE_MD5: "e89eaefb87a5edc4194b176c656a0516", 
    ARCHIVE_CODE_FILE_MD5: "dc93623ad3aff1849b1357d3d36b7eff", 
    IOS_CODE_FILE_MD5: "164a4abee3f7c7a32e7fcf3b5f5a9125",
    enableArchiveMode: true,
    // Compatibility default. The local split CLI rewrites this literal to
    // true only after a successful archive split with a non-empty boot closure;
    // it permits an earlier parallel fetch, while main still waits for archive.
    archiveBootClosureReady: false
}
