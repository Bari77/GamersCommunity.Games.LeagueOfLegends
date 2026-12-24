import { LfgAdDto } from "@gamerscommunity-dev/gc-widgets";

export interface LfgMessageDto extends LfgAdDto {
    regionCode?: string | null;
    laneCode?: string | null;
    teamPublicId?: string | null;
    teamName?: string | null;
    teamDiscriminator?: string | null;
    teamTag?: string | null;
}
