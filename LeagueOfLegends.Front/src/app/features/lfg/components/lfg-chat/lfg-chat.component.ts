import { Component, computed, inject, input, OnDestroy, OnInit } from "@angular/core";
import {
    LfgChatComponent as GcLfgChatComponent,
    LfgChatNeedsSheetDirective,
    LfgChatPublishErrorDirective,
    LfgChatLabels,
} from "@gamerscommunity-dev/gc-widgets";
import { LFG_KIND_TEAM, LfgKind } from "@features/lfg/models/lfg-message.model";
import { LfgChatStore } from "@features/lfg/stores/lfg-chat.store";
import { LfgRealtimeService } from "@features/lfg/services/lfg-realtime.service";
import { CreateSheetWallComponent } from "@shared/components/create-sheet-wall/create-sheet-wall.component";

@Component({
    standalone: true,
    selector: "lol-lfg-chat",
    imports: [GcLfgChatComponent, LfgChatNeedsSheetDirective, LfgChatPublishErrorDirective, CreateSheetWallComponent],
    providers: [LfgChatStore],
    templateUrl: "./lfg-chat.component.html",
    styleUrl: "./lfg-chat.component.scss",
})
export class LfgChatComponent implements OnInit, OnDestroy {
    public readonly kind = input<LfgKind>("player");

    public readonly store = inject(LfgChatStore);
    public readonly realtime = inject(LfgRealtimeService);

    protected readonly sheetWallMessage = $localize`:@@lol.sheet.wall.lfgMessage:Create your player profile to post in this chat.`;

    protected readonly labels: LfgChatLabels = {
        live: $localize`:@@lol.home.lfg.live:Live`,
        empty: $localize`:@@lol.home.lfg.empty:No messages yet. Say hello!`,
        loadingOlder: $localize`:@@lol.home.lfg.loadingOlder:Loading older messages…`,
        newMessages: $localize`:@@lol.home.lfg.newMessages:New messages`,
        composePlaceholder: $localize`:@@lol.home.lfg.bodyPlaceholder:Type a message…`,
        posterPickerPlaceholder: $localize`:@@lol.home.recruit.teamPicker:Post as…`,
        muted: $localize`:@@lol.home.lfg.muted:You are muted and cannot post LFG messages.`,
        noPoster: $localize`:@@lol.home.recruit.noTeam:Only team captains, coaches and managers can post here.`,
        pickPoster: $localize`:@@lol.home.recruit.pickTeam:Pick the team you are posting for to enable the composer.`,
        cooldown: $localize`:@@lol.home.lfg.cooldown:Please wait`,
        cooldownHint: $localize`:@@lol.home.lfg.cooldownHint: before posting again.`,
        login: $localize`:@@lol.home.lfg.login:Log in`,
        loginHint: $localize`:@@lol.home.lfg.loginHint: to join the global LFG chat.`,
        loginHref: "/users/login",
        actions: $localize`:@@lol.home.lfg.actions:Actions`,
        delete: $localize`:@@lol.home.lfg.delete:Delete`,
        report: $localize`:@@lol.home.lfg.report:Report`,
        reported: $localize`:@@lol.home.lfg.reported:Reported`,
        confirmDelete: $localize`:@@lol.home.lfg.confirmDelete:Delete?`,
        confirmReport: $localize`:@@lol.home.lfg.confirmReport:Report?`,
        confirm: $localize`:@@lol.home.lfg.confirm:Confirm`,
        cancel: $localize`:@@lol.home.lfg.cancel:Cancel`,
        deleted: $localize`:@@lol.home.lfg.deleted:Message deleted by a moderator`,
    };

    protected readonly title = computed(() =>
        this.isTeamRecruitment()
            ? $localize`:@@lol.home.recruit.label:Team recruitment`
            : $localize`:@@lol.home.lfg.label:Looking for group`,
    );

    public async ngOnInit(): Promise<void> {
        await this.store.init(this.kind());
    }

    public ngOnDestroy(): void {
        this.store.destroy();
    }

    protected isTeamRecruitment(): boolean {
        return this.kind() === LFG_KIND_TEAM;
    }

    protected onSend(body: string): void {
        void this.store.send(body);
    }

    protected onRequestOlder(): void {
        void this.store.loadOlder();
    }
}
