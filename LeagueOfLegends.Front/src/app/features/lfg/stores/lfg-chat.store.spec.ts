import { TestBed } from "@angular/core/testing";
import { GameMembershipStore } from "@core/stores/game-membership.store";
import { LfgMessage } from "@features/lfg/models/lfg-message.model";
import { LfgChatService } from "@features/lfg/services/lfg-chat.service";
import { LfgRealtimeHandler } from "@features/lfg/services/lfg-realtime-handler";
import { LfgRealtimeService } from "@features/lfg/services/lfg-realtime.service";
import { PostableTeamsService } from "@features/lfg/services/postable-teams.service";
import { Subject } from "rxjs";
import { LfgChatStore } from "./lfg-chat.store";

function message(publicId: string): LfgMessage {
    const now = new Date().toISOString();
    return LfgMessage.fromDto({
        publicId,
        kind: "player",
        body: "Hello",
        senderNickname: "Someone",
        senderDiscriminator: "0001",
        creationDate: now,
        expiresAt: now,
        playerPublicId: "player",
        platformUserPublicId: "",
        senderAvatarUrl: "",
        regionCode: null,
        laneCode: null,
        teamPublicId: null,
        teamName: null,
        teamDiscriminator: null,
        teamTag: null,
    });
}

describe("LfgChatStore", () => {
    it("applies the deletions announced while the messages were loading", async () => {
        const page = new Subject<LfgMessage[]>();
        let hub!: LfgRealtimeHandler;
        TestBed.configureTestingModule({
            providers: [
                LfgChatStore,
                { provide: LfgChatService, useValue: { listRecent: (): Subject<LfgMessage[]> => page } },
                { provide: PostableTeamsService, useValue: {} },
                {
                    provide: GameMembershipStore,
                    useValue: {
                        whenResolved: async (): Promise<void> => {},
                        session: (): null => null,
                        playerPublicId: (): null => null,
                    },
                },
                {
                    provide: LfgRealtimeService,
                    useValue: {
                        status: (): string => "connected",
                        connect: async (handler: LfgRealtimeHandler): Promise<void> => {
                            hub = handler;
                        },
                    },
                },
            ],
        });
        const store = TestBed.inject(LfgChatStore);

        const ready = store.init("player");
        hub.deleted("withdrawn", true);
        hub.deleted("moderated", false);
        await Promise.resolve();
        await Promise.resolve();
        page.next([message("withdrawn"), message("moderated"), message("kept")]);
        page.complete();
        await ready;

        expect(store.messages().map((item) => [item.publicId, item.isDeleted])).toEqual([
            ["moderated", true],
            ["kept", false],
        ]);
    });
});
