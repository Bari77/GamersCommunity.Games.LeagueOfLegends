import { inject, Injectable } from "@angular/core";
import { LfgChatMessage, LfgChatPosterOption, LfgChatStore as GcLfgChatStore } from "@gamerscommunity-dev/gc-widgets";
import { LOL_GAME_URL } from "@core/constants/game.constants";
import { CreateLfgMessageRequestDto } from "@features/lfg/dto/create-lfg-message-request.dto";
import { LFG_KIND_TEAM, LfgMessage } from "@features/lfg/models/lfg-message.model";
import { LfgChatService } from "@features/lfg/services/lfg-chat.service";
import { LfgRealtimeService } from "@features/lfg/services/lfg-realtime.service";
import { PostableTeamsService } from "@features/lfg/services/postable-teams.service";
import { gameTerm } from "@shared/pipes/game-term.pipe";
import { firstValueFrom } from "rxjs";

/** Public chat where players look for a group, and where teams recruit. */
@Injectable()
export class LfgChatStore extends GcLfgChatStore<LfgMessage, CreateLfgMessageRequestDto> {
    protected readonly ads = inject(LfgChatService);
    protected readonly realtime = inject(LfgRealtimeService);
    protected readonly groupKind = LFG_KIND_TEAM;

    private readonly teams = inject(PostableTeamsService);

    protected async listPosters(): Promise<LfgChatPosterOption[]> {
        const teams = await firstValueFrom(this.teams.listPostable());
        return teams.map((team) => ({ publicId: team.publicId, handleLabel: team.handleLabel() }));
    }

    protected createRequest(body: string, teamPublicId: string | null): CreateLfgMessageRequestDto {
        return { body, ...(teamPublicId ? { teamPublicId } : {}) };
    }

    protected present(ad: LfgMessage): Pick<LfgChatMessage, "avatarUrl" | "senderLink" | "metaParts"> {
        const terms = [ad.regionCode, ad.laneCode].filter((code) => !!code).map((code) => gameTerm(code));
        return {
            avatarUrl: this.avatarOf(ad),
            senderLink: this.linkOf(ad),
            metaParts: terms.length ? terms : undefined,
        };
    }

    private avatarOf(ad: LfgMessage): string | null {
        if (ad.isTeamAd()) {
            return null;
        }
        const session = this.session();
        const isMine = !!session && ad.platformUserPublicId === session.publicId;
        return (isMine && session.avatarUrl) || ad.senderAvatarUrl || null;
    }

    private linkOf(ad: LfgMessage): string[] | null {
        if (ad.isTeamAd() && ad.teamPublicId) {
            return [`${LOL_GAME_URL}/teams`, ad.teamPublicId];
        }
        return ad.playerPublicId ? [`${LOL_GAME_URL}/players`, ad.playerPublicId] : null;
    }
}
