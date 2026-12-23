import { Injectable } from "@angular/core";
import { LfgAdsService } from "@gamerscommunity-dev/gc-widgets";
import { CreateLfgMessageRequestDto } from "@features/lfg/dto/create-lfg-message-request.dto";
import { LfgMessage } from "@features/lfg/models/lfg-message.model";

@Injectable()
export class LfgChatService extends LfgAdsService<LfgMessage, CreateLfgMessageRequestDto> {
    public constructor() {
        super(LfgMessage);
    }
}
