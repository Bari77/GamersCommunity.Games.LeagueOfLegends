import { computed, Injectable, inject, signal } from "@angular/core";
import { CreateLfgMessageRequestDto } from "@features/lfg/dto/create-lfg-message-request.dto";
import { LFG_KIND_TEAM, LfgKind, LfgMessage } from "@features/lfg/models/lfg-message.model";
import { PostableTeam } from "@features/lfg/models/postable-team.model";
import { GameMembershipStore } from "@core/stores/game-membership.store";
import { LfgChatService } from "@features/lfg/services/lfg-chat.service";
import { PostableTeamsService } from "@features/lfg/services/postable-teams.service";
import { LFG_CONNECT_TIMEOUT_MS, LfgRealtimeService } from "@features/lfg/services/lfg-realtime.service";
import { LfgRealtimeHandler } from "@features/lfg/services/lfg-realtime-handler";
import { firstValueFrom } from "rxjs";

const PAGE_SIZE = 50;
const POST_COOLDOWN_MS = 3 * 60 * 1000;
const MESSAGE_GONE = "LFG_AD_NOT_FOUND";

/** The Gateway answers every refusal of a game with the same status: only the code tells them apart. */
function errorCode(err: unknown): string | undefined {
    return (err as { error?: { Code?: string } })?.error?.Code;
}

@Injectable()
export class LfgChatStore {
    public readonly messages = computed(() => this.$messages());
    public readonly loading = computed(() => this.$loading());
    /**
     * The thread shows placeholders until both its messages and the hub have answered. When the hub is
     * unavailable, messages that are late as well stop being waited for.
     */
    public readonly waiting = computed(() => {
        const status = this.realtime.status();
        return status === "connecting" || (this.$loading() && !(this.$overdue() && status === "offline"));
    });
    public readonly loadingOlder = computed(() => this.$loadingOlder());
    public readonly hasMore = computed(() => this.$hasMore());
    public readonly posting = computed(() => this.$posting());
    public readonly publishError = computed(() => this.$publishError());
    public readonly cooldownUntil = computed(() => this.$cooldownUntil());
    public readonly cooldownSeconds = computed(() => this.$cooldownSeconds());

    public readonly session = computed(() => this.membership.session());
    public readonly playerPublicId = computed(() => this.membership.playerPublicId());
    /** Moderators may delete any message, even without a player sheet. */
    public readonly canDelete = computed(() => this.membership.isModerator());
    /** Any account may report, even without a player sheet. */
    public readonly canReport = computed(() => this.membership.isAuthenticated());
    /** A refused message, handed back to its author. */
    public readonly draft = computed(() => this.$draft());
    public readonly isMuted = computed(() => this.session()?.activeMute != null);

    /** Posting an ad ties it to a player sheet, so a visitor without one may only read. */
    public readonly canPost = computed(() => this.membership.isAuthenticated() && this.membership.hasSheet());

    /** Logged in but sheet-less: the composer is replaced by an invitation to create it. */
    public readonly needsSheet = computed(() => this.membership.needsSheet());

    /** Teams the player may post for. Only loaded on the team recruitment thread. */
    public readonly postableTeams = computed(() => this.$postableTeams());

    /** Public id of the team the next ad is published for. Always null on the player thread. */
    public readonly postingAs = computed(() => this.$postingAs());

    public readonly canSend = computed(
        () =>
            this.canPost() &&
            !this.isMuted() &&
            !this.$posting() &&
            (this.kind !== LFG_KIND_TEAM || this.$postingAs() !== null) &&
            Date.now() >= this.$cooldownUntil(),
    );

    /** No team grants captain/coach/manager, so the recruitment composer can never be unlocked. */
    public readonly hasNoPostableTeam = computed(
        () => this.kind === LFG_KIND_TEAM && this.canPost() && this.$postableTeams().length === 0,
    );

    private kind: LfgKind = "player";
    private realtimeHandler: LfgRealtimeHandler | null = null;

    private readonly chat = inject(LfgChatService);
    private readonly teams = inject(PostableTeamsService);
    private readonly membership = inject(GameMembershipStore);
    private readonly realtime = inject(LfgRealtimeService);
    /** Messages deleted while this page is open, and whether their author did it. */
    private readonly takenOff = new Map<string, boolean>();
    private cooldownTimer: ReturnType<typeof setInterval> | null = null;
    private readonly $messages = signal<LfgMessage[]>([]);
    private readonly $loading = signal(true);
    private readonly $overdue = signal(false);
    private readonly $loadingOlder = signal(false);
    private readonly $hasMore = signal(true);
    private readonly $posting = signal(false);
    private readonly $publishError = signal<string | null>(null);
    private readonly $draft = signal("");
    private readonly $reported = signal<ReadonlySet<string>>(new Set());
    private readonly $cooldownUntil = signal(0);
    private readonly $cooldownSeconds = signal(0);
    private readonly $postableTeams = signal<PostableTeam[]>([]);
    private readonly $postingAs = signal<string | null>(null);

    public async init(kind: LfgKind): Promise<void> {
        this.kind = kind;
        this.$loading.set(true);
        this.$overdue.set(false);
        // Both threads share one hub, so each store keeps only what belongs to its kind.
        this.realtimeHandler = {
            created: (message): void => {
                if (message.kind === this.kind) {
                    this.appendMessage(message);
                }
            },
            deleted: (publicId, byAuthor): void => this.takeOff(publicId, byAuthor),
        };
        void this.realtime.connect(this.realtimeHandler);
        const deadline = setTimeout(() => this.$overdue.set(true), LFG_CONNECT_TIMEOUT_MS);
        try {
            await this.loadSession();
            const messages = await firstValueFrom(this.chat.listRecent(kind));
            // The hub may already have delivered messages published after this page was read.
            const listed = new Set(messages.map((message) => message.publicId));
            this.$messages.update((live) =>
                this.withoutTakenOff([...messages, ...live.filter((message) => !listed.has(message.publicId))]),
            );
            this.$hasMore.set(messages.length >= PAGE_SIZE);
            this.syncCooldownFromMessages(messages);
        } finally {
            clearTimeout(deadline);
            this.$loading.set(false);
        }
    }

    public async send(body: string): Promise<void> {
        const trimmed = body.trim();
        if (!trimmed || !this.canSend()) {
            return;
        }

        this.$posting.set(true);
        this.$draft.set("");
        this.$publishError.set(null);
        try {
            const teamPublicId = this.$postingAs();
            const payload: CreateLfgMessageRequestDto = {
                body: trimmed,
                ...(teamPublicId ? { teamPublicId } : {}),
            };
            const message = await firstValueFrom(this.chat.send(payload));
            this.appendMessage(message);
            this.$cooldownUntil.set(Date.now() + POST_COOLDOWN_MS);
            this.startCooldownTicker();
        } catch (err: unknown) {
            this.$draft.set(trimmed);
            const code = errorCode(err);
            if (code === "COOLDOWN") {
                this.$cooldownUntil.set(Date.now() + POST_COOLDOWN_MS);
                this.startCooldownTicker();
            } else if (code === "MUTED" || code === "BANNED" || code === "SANCTIONS_UNAVAILABLE") {
                this.$publishError.set(code);
            } else if (!code?.startsWith("MESSAGE_")) {
                // The shell explains what the chat rules refused.
                this.$publishError.set(code ?? "UNKNOWN");
            }
            throw err;
        } finally {
            this.$posting.set(false);
        }
    }

    /** A refusal is shown by the shell, and the message then stays in the thread. */
    public async remove(publicId: string): Promise<void> {
        const target = this.$messages().find((message) => message.publicId === publicId);
        const byAuthor = target?.isMine(this.session()?.publicId, this.playerPublicId()) ?? false;
        try {
            await firstValueFrom(this.chat.remove(publicId));
            this.takeOff(publicId, byAuthor);
        } catch (err: unknown) {
            this.dropIfGone(publicId, err);
        }
    }

    public isReported(publicId: string): boolean {
        return this.$reported().has(publicId);
    }

    /** The shell confirms a report, or shows why it failed. */
    public async report(publicId: string): Promise<void> {
        try {
            await firstValueFrom(this.chat.report(publicId));
            this.$reported.update((current) => new Set(current).add(publicId));
        } catch (err: unknown) {
            this.dropIfGone(publicId, err);
        }
    }

    public async loadOlder(): Promise<boolean> {
        const current = this.$messages();
        if (!this.$hasMore() || this.$loadingOlder() || current.length === 0) {
            return false;
        }

        const oldest = current[0];
        this.$loadingOlder.set(true);
        try {
            const page = await firstValueFrom(this.chat.listBefore(this.kind, oldest));
            if (page.length === 0) {
                this.$hasMore.set(false);
                return false;
            }

            const known = new Set(current.map((item) => item.publicId));
            const older = page.filter((item) => !known.has(item.publicId));
            this.$messages.update((latest) => this.withoutTakenOff([...older, ...latest]));
            this.$hasMore.set(page.length >= PAGE_SIZE);
            return older.length > 0;
        } finally {
            this.$loadingOlder.set(false);
        }
    }

    public destroy(): void {
        this.stopCooldownTicker();
        if (this.realtimeHandler) {
            void this.realtime.disconnect(this.realtimeHandler);
            this.realtimeHandler = null;
        }
    }

    public selectTeam(teamPublicId: string): void {
        this.$postingAs.set(teamPublicId);
    }

    /** Reading the chat must never create anything, so the sheet is only looked up, never loaded. */
    private async loadSession(): Promise<void> {
        await this.membership.whenResolved();
        const session = this.session();
        if (!session) {
            this.$postableTeams.set([]);
            this.$postingAs.set(null);
            return;
        }

        if (this.kind !== LFG_KIND_TEAM || !this.canPost()) {
            return;
        }

        try {
            await this.loadPostableTeams();
        } catch {
            this.$postableTeams.set([]);
            this.$postingAs.set(null);
        }
    }

    /**
     * A single team is pre-selected so nothing is asked of a player who only leads one. With
     * several, the composer waits for an explicit choice to avoid posting for the wrong team.
     */
    private async loadPostableTeams(): Promise<void> {
        const teams = await firstValueFrom(this.teams.listPostable());
        this.$postableTeams.set(teams);
        this.$postingAs.set(teams.length === 1 ? teams[0].publicId : null);
    }

    /** A message withdrawn by its author disappears; one deleted by a moderator leaves a card. */
    private takeOff(publicId: string, byAuthor: boolean): void {
        this.takenOff.set(publicId, byAuthor);
        this.$messages.update((current) => this.withoutTakenOff(current));
    }

    /** Also covers a page read just before a deletion that the hub announced first. */
    private withoutTakenOff(messages: LfgMessage[]): LfgMessage[] {
        return messages
            .filter((message) => this.takenOff.get(message.publicId) !== true)
            .map((message) => (this.takenOff.has(message.publicId) ? message.asDeleted() : message));
    }

    /** Someone else took it off first, and this page missed it: nothing tells who. */
    private dropIfGone(publicId: string, err: unknown): void {
        if (errorCode(err) === MESSAGE_GONE) {
            this.takeOff(publicId, true);
        }
    }

    private appendMessage(message: LfgMessage): void {
        const current = this.$messages();
        if (current.some((item) => item.publicId === message.publicId)) {
            return;
        }
        this.$messages.set([...current, message]);
        if (message.isMine(this.session()?.publicId, this.playerPublicId())) {
            this.syncCooldownFromMessages([...current, message]);
        }
    }

    private syncCooldownFromMessages(messages: LfgMessage[]): void {
        const playerPublicId = this.playerPublicId();
        if (!playerPublicId) {
            return;
        }

        const lastMine = messages.filter((message) => message.playerPublicId === playerPublicId).at(-1);
        if (!lastMine) {
            return;
        }

        const until = lastMine.creationDate.getTime() + POST_COOLDOWN_MS;
        if (until > Date.now()) {
            this.$cooldownUntil.set(until);
            this.startCooldownTicker();
        }
    }

    private startCooldownTicker(): void {
        this.tickCooldown();
        if (this.cooldownTimer) {
            return;
        }
        this.cooldownTimer = setInterval(() => this.tickCooldown(), 1000);
    }

    private tickCooldown(): void {
        const remaining = Math.max(0, Math.ceil((this.$cooldownUntil() - Date.now()) / 1000));
        this.$cooldownSeconds.set(remaining);
        if (remaining === 0) {
            this.stopCooldownTicker();
        }
    }

    private stopCooldownTicker(): void {
        if (!this.cooldownTimer) {
            return;
        }
        clearInterval(this.cooldownTimer);
        this.cooldownTimer = null;
    }
}
