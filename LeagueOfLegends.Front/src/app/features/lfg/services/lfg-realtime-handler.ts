import { LfgMessage } from "@features/lfg/models/lfg-message.model";

export interface LfgRealtimeHandler {
    created(message: LfgMessage): void;
    deleted(publicId: string, byAuthor: boolean): void;
}
