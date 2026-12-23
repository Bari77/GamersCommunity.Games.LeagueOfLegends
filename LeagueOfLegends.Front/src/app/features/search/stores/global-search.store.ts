import { computed, inject, Injectable } from "@angular/core";
import { ScopedSearchStore } from "@gamerscommunity-dev/gc-sdk";
import { PlayerSearchRequestDto } from "@features/players/dto/player-search-request.dto";
import { PlayersService } from "@features/players/services/players.service";
import { TeamSearchRequestDto } from "@features/teams/dto/team-search-request.dto";
import { TeamsService } from "@features/teams/services/teams.service";
import { SearchCriteria } from "../models/search-criteria.model";
import { SearchHit } from "../models/search-hit.model";

export type SearchScope = "all" | "teams" | "players";
export const EMPTY_CRITERIA: SearchCriteria = {
    query: "",
    scope: "all",
    idRegion: null,
    idLane: null,
    idMissingLane: null,
    minSoloTier: null,
    minMembers: null,
    openRoster: false,
    lookingForTeam: false,
};

/** Search across teams and players, one tab per type. */
@Injectable()
export class GlobalSearchStore extends ScopedSearchStore<Exclude<SearchScope, "all">, SearchCriteria> {
    public readonly teams = this.source("teams", (criteria, page) =>
        this.teamsService.search({ ...this.teamRequest(criteria), ...page }),
    );

    public readonly players = this.source("players", (criteria, page) =>
        this.playersService.search({ ...this.playerRequest(criteria), ...page }),
    );

    /**
     * The single team or player answering a handle search, which is what typing `Name#1234` asks
     * for.
     */
    public readonly handleMatch = computed<SearchHit | null>(() => {
        const criteria = this.criteria();
        if (criteria.scope !== "all" || !criteria.query.includes("#")) {
            return null;
        }

        const teams = this.teams();
        const players = this.players();
        if (teams.length + players.length !== 1) {
            return null;
        }

        return teams.length === 1
            ? { kind: "team", publicId: teams[0].publicId }
            : { kind: "player", publicId: players[0].publicId };
    });

    private readonly teamsService = inject(TeamsService);
    private readonly playersService = inject(PlayersService);

    public constructor() {
        super(EMPTY_CRITERIA);
    }

    private teamRequest(criteria: SearchCriteria): TeamSearchRequestDto {
        const query = criteria.query.trim();
        return {
            ...(query ? { query } : {}),
            ...(criteria.idRegion !== null ? { idRegion: criteria.idRegion } : {}),
            ...(criteria.minMembers !== null ? { minMembers: criteria.minMembers } : {}),
            ...(criteria.idMissingLane !== null ? { idMissingLane: criteria.idMissingLane } : {}),
            ...(criteria.openRoster ? { openRoster: true } : {}),
        };
    }

    private playerRequest(criteria: SearchCriteria): PlayerSearchRequestDto {
        const query = criteria.query.trim();
        return {
            ...(query ? { query } : {}),
            ...(criteria.idRegion !== null ? { idRegion: criteria.idRegion } : {}),
            ...(criteria.idLane !== null ? { idLane: criteria.idLane } : {}),
            ...(criteria.minSoloTier ? { minSoloTier: criteria.minSoloTier } : {}),
            ...(criteria.lookingForTeam ? { lookingForTeam: true } : {}),
        };
    }
}
