import { computed, Injectable, signal } from "@angular/core";
import { LfgMessage } from "@features/lfg/models/lfg-message.model";
import { environment } from "environments/environment";
import * as signalR from "@microsoft/signalr";
import { LfgMessageDeletedPayloadDto } from "../dto/lfg-message-deleted-payload.dto";
import { LfgMessagePayloadDto } from "../dto/lfg-message-payload.dto";
import { LfgRealtimeHandler } from "./lfg-realtime-handler";

export type LfgRealtimeStatus = "offline" | "connecting" | "connected";

/** Past this delay a connection still pending is reported as unavailable. */
export const LFG_CONNECT_TIMEOUT_MS = 10_000;

@Injectable()
export class LfgRealtimeService {
    public readonly status = computed(() => this.$status());
    public readonly isLive = computed(() => this.$status() === "connected");
    public readonly connectingMessage = $localize`:@@lol.home.lfg.realtime.connecting:Connecting…`;
    public readonly offlineMessage = $localize`:@@lol.home.lfg.realtime.offline:Live updates are unavailable. New messages may appear with a delay.`;

    private readonly $status = signal<LfgRealtimeStatus>("connecting");

    private connection: signalR.HubConnection | null = null;
    private readonly handlers = new Set<LfgRealtimeHandler>();

    public async connect(handler: LfgRealtimeHandler): Promise<void> {
        this.handlers.add(handler);
        if (!environment.hubUrl) {
            this.$status.set("offline");
            return;
        }

        if (this.connection && this.connection.state !== signalR.HubConnectionState.Disconnected) {
            return;
        }

        this.$status.set("connecting");
        void this.teardown();

        const connection = new signalR.HubConnectionBuilder()
            .withUrl(environment.hubUrl)
            .withAutomaticReconnect([0, 2_000, 5_000, 10_000])
            .build();
        this.connection = connection;

        connection.on("lfg.message.created", (payload: LfgMessagePayloadDto) => {
            const message = LfgMessage.fromDto({
                publicId: payload.publicId,
                kind: payload.kind ?? "player",
                body: payload.body,
                senderNickname: payload.senderNickname,
                senderDiscriminator: payload.senderDiscriminator,
                creationDate: payload.creationDate,
                expiresAt: payload.expiresAt ?? payload.creationDate,
                playerPublicId: payload.playerPublicId,
                platformUserPublicId: payload.platformUserPublicId,
                senderAvatarUrl: payload.senderAvatarUrl ?? "",
                regionCode: payload.regionCode ?? null,
                laneCode: payload.laneCode ?? null,
                teamPublicId: payload.teamPublicId ?? null,
                teamName: payload.teamName ?? null,
                teamDiscriminator: payload.teamDiscriminator ?? null,
                teamTag: payload.teamTag ?? null,
            });
            for (const handler of this.handlers) {
                handler.created(message);
            }
        });

        connection.on("lfg.message.deleted", (payload: LfgMessageDeletedPayloadDto) => {
            for (const handler of this.handlers) {
                handler.deleted(payload.publicId, payload.byAuthor ?? false);
            }
        });

        // A connection dropped by a page change must not speak for the one that replaced it.
        const report = (status: LfgRealtimeStatus): void => {
            if (this.connection === connection) {
                this.$status.set(status);
            }
        };
        connection.onreconnected(() => report("connected"));
        connection.onclose(() => report("offline"));

        // The attempt goes on after the deadline: a slow server still ends up connected.
        const deadline = setTimeout(() => report("offline"), LFG_CONNECT_TIMEOUT_MS);
        try {
            await connection.start();
            report("connected");
        } catch {
            report("offline");
        } finally {
            clearTimeout(deadline);
        }
    }

    public async disconnect(handler: LfgRealtimeHandler): Promise<void> {
        this.handlers.delete(handler);
        if (this.handlers.size > 0) {
            return;
        }

        this.$status.set("offline");
        await this.teardown();
    }

    private async teardown(): Promise<void> {
        const connection = this.connection;
        this.connection = null;
        try {
            await connection?.stop();
        } catch {
            // ignore
        }
    }
}
