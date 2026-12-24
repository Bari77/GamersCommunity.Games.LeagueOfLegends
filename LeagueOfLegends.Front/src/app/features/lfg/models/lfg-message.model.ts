import { LfgAd } from "@gamerscommunity-dev/gc-widgets";
import { LfgMessageDto } from "@features/lfg/dto/lfg-message.dto";

export type LfgKind = "player" | "team";

export const LFG_KIND_PLAYER: LfgKind = "player";
export const LFG_KIND_TEAM: LfgKind = "team";

export class LfgMessage extends LfgAd {
    public readonly regionCode: string | null;
    public readonly laneCode: string | null;
    public readonly teamPublicId: string | null;
    public readonly teamName: string | null;
    public readonly teamDiscriminator: string | null;
    public readonly teamTag: string | null;

    private constructor(dto: LfgMessageDto) {
        super(dto);
        this.regionCode = dto.regionCode ?? null;
        this.laneCode = dto.laneCode ?? null;
        this.teamPublicId = dto.teamPublicId ?? null;
        this.teamName = dto.teamName ?? null;
        this.teamDiscriminator = dto.teamDiscriminator ?? null;
        this.teamTag = dto.teamTag ?? null;
    }

    public static fromDto(dto: LfgMessageDto): LfgMessage {
        return new LfgMessage(dto);
    }

    public isTeamAd(): boolean {
        return this.kind === LFG_KIND_TEAM && !!this.teamPublicId;
    }

    public override initial(): string {
        return this.isTeamAd() && this.teamTag ? this.teamTag.charAt(0) : super.initial();
    }

    protected groupHandle(): string | null {
        return this.isTeamAd() ? `${this.teamName}#${this.teamDiscriminator}` : null;
    }
}
