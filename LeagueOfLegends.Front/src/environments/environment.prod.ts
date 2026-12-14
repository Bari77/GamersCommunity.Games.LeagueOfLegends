import { Environment } from "@core/models/environment.model";

/** Replaces environment.ts in the prod image (Dockerfile, APP_ENV=prod). */
export const environment: Environment = {
    production: true,
    apiUrl: "https://gc-api.bariserv.net/api",
    useMocks: false,
    hubUrl: "https://gc-api.bariserv.net/hubs/lfg?game=leagueoflegends",
    assetsBaseUrl: "https://host.bariserv.net/GamersCommunity",
};
