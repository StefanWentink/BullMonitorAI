const apiTarget = process.env["services__api__http__0"]
    ?? process.env["services__api__https__0"]
    ?? "http://localhost:6000"

const syncTarget = process.env["services__sync-worker__sync-http__0"]
    ?? process.env["services__sync-worker__http__0"]
    ?? "http://localhost:6001"

const mlTarget = process.env["services__ml-worker__ml-http__0"]
    ?? process.env["services__ml-worker__http__0"]
    ?? "http://localhost:6002"

console.log("[proxy] apiTarget  =", apiTarget);
console.log("[proxy] syncTarget =", syncTarget, "  (env sync-http:", process.env["services__sync-worker__sync-http__0"], ", env http:", process.env["services__sync-worker__http__0"], ")");
console.log("[proxy] mlTarget   =", mlTarget,   "  (env ml-http:",   process.env["services__ml-worker__ml-http__0"],     ", env http:", process.env["services__ml-worker__http__0"],   ")");

module.exports = {
    // Sync endpoints → SyncWorker
    "/api/sync": {
        target: syncTarget,
        secure: false,
        changeOrigin: true,
        logLevel: "info"
    },
    // Seed endpoints → SyncWorker
    "/api/seed": {
        target: syncTarget,
        secure: false,
        changeOrigin: true,
        logLevel: "info"
    },
    // Maintenance endpoints → SyncWorker
    "/api/maintenance": {
        target: syncTarget,
        secure: false,
        changeOrigin: true,
        logLevel: "info"
    },
    // ML training endpoints → MlWorker
    "/api/ml/train": {
        target: mlTarget,
        secure: false,
        changeOrigin: true,
        logLevel: "info"
    },
    "/api/ml/models/train": {
        target: mlTarget,
        secure: false,
        changeOrigin: true,
        logLevel: "info"
    },
    // All other /api calls → API (reads + ML inference)
    "/api": {
        target: apiTarget,
        secure: false,
        changeOrigin: true,
        logLevel: "info"
    }
};
