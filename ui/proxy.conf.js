const apiTarget = process.env["services__api__http__0"]
    ?? process.env["services__api__https__0"]
    ?? "http://localhost:5267";

module.exports = {
    "/api": {
        target: apiTarget,
        secure: false,
        changeOrigin: true,
        logLevel: "info"
    }
};
