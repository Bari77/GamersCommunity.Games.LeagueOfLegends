import { Injectable } from "@angular/core";
import { LfgRealtimeService as GcLfgRealtimeService } from "@gamerscommunity-dev/gc-widgets";
import { LfgMessage } from "@features/lfg/models/lfg-message.model";
import { environment } from "environments/environment";

@Injectable()
export class LfgRealtimeService extends GcLfgRealtimeService<LfgMessage> {
    public readonly connectingMessage = $localize`:@@lol.home.lfg.realtime.connecting:Connecting…`;
    public readonly offlineMessage = $localize`:@@lol.home.lfg.realtime.offline:Live updates are unavailable. New messages may appear with a delay.`;

    public constructor() {
        super(environment.hubUrl, LfgMessage);
    }
}
