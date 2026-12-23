import { Component, input } from "@angular/core";
import { PlayerMediaKind } from "@gamerscommunity-dev/gc-sdk";
import { PlayerMediaManagerComponent, PlayerMediaManagerLabels } from "@gamerscommunity-dev/gc-widgets";

@Component({
    standalone: true,
    selector: "lol-media-manager",
    imports: [PlayerMediaManagerComponent],
    templateUrl: "./media-manager.component.html",
    styleUrl: "./media-manager.component.scss",
})
export class MediaManagerComponent {
    public readonly playerPublicId = input.required<string>();
    public readonly kind = input.required<PlayerMediaKind>();

    protected readonly labels: PlayerMediaManagerLabels = {
        emptyPhoto: $localize`:@@lol.media.emptyPhoto:No picture shared yet.`,
        emptyVideo: $localize`:@@lol.media.emptyVideo:No video shared yet.`,
        emptyStream: $localize`:@@lol.media.emptyStream:No stream declared yet.`,
    };
}
