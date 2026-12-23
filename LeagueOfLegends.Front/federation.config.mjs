import { withNativeFederation, shareAll } from "@angular-architects/native-federation-v4/config";

export default withNativeFederation({
    name: "leagueOfLegends",
    exposes: {
        "./Routes": "./src/app/league-of-legends.routes.ts",
    },
    shared: {
        ...shareAll(
            { singleton: true, strictVersion: true, requiredVersion: "auto", build: "package" },
            {
                overrides: {
                    "@angular/core": {
                        singleton: true,
                        strictVersion: true,
                        requiredVersion: "auto",
                        build: "package",
                        includeSecondaries: { keepAll: true },
                    },
                    "@angular/platform-browser": {
                        singleton: true,
                        strictVersion: true,
                        requiredVersion: "auto",
                        build: "package",
                        includeSecondaries: { keepAll: true },
                    },
                    "@angular/animations": {
                        singleton: true,
                        strictVersion: true,
                        requiredVersion: "auto",
                        build: "package",
                        includeSecondaries: { keepAll: true },
                    },
                    "@angular/cdk": {
                        singleton: true,
                        strictVersion: true,
                        requiredVersion: "21.0.6",
                        build: "package",
                        includeSecondaries: { keepAll: true },
                    },
                    "zone.js": { singleton: true, strictVersion: true, requiredVersion: "auto" },
                    "@gamerscommunity-dev/gc-ui": {
                        singleton: true,
                        strictVersion: true,
                        requiredVersion: "auto",
                        build: "package",
                    },
                },
            },
        ),
    },
    skip: [
        // SCSS-only package — bundled via angular.json styles, not federation.
        "@gamerscommunity-dev/gc-theme",
        // Ship raw .ts: the Angular compiler must see them, the federation bundler cannot.
        "@gamerscommunity-dev/gc-sdk",
        "@gamerscommunity-dev/gc-widgets",
        "@gamerscommunity-dev/gc-playground",
        /^@gamerscommunity-dev\/gc-playground\//,
        "rxjs/ajax",
        "rxjs/fetch",
        "rxjs/testing",
        "rxjs/webSocket",
        "@angular/cdk/schematics",
        "zone.js/node",
        "zone.js/testing",
        "@angular/cli",
        "@angular/build",
        "@angular/compiler-cli",
        "@angular-architects/native-federation-v4",
        "@softarc/native-federation-orchestrator",
    ],
    features: { denseChunking: true },
});
