import { Environment } from "@core/models/environment.model";

export const environment: Environment = {
    production: false,
    apiUrl: "http://localhost:8083/api",
    useMocks: false,
    assetsBaseUrl: "https://host.bariserv.net/GamersCommunity",
    hubUrl: "http://localhost:5000/hubs/lfg?game=leagueoflegends",
};
