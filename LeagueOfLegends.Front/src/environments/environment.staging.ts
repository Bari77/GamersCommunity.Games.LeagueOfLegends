import { Environment } from "@core/models/environment.model";

/** Replaces environment.ts in the staging image (Dockerfile, APP_ENV=staging). */
export const environment: Environment = {
    production: true,
    apiUrl: "https://gc-api-staging.bariserv.net/api",
    useMocks: false,
    hubUrl: "https://gc-api-staging.bariserv.net/hubs/lfg?game=leagueoflegends",
    assetsBaseUrl: "https://host.bariserv.net/GamersCommunity",
};
