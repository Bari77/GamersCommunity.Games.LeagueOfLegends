import { Component, computed, input, output } from "@angular/core";
import { PresentationComponent, PresentationLabels } from "@gamerscommunity-dev/gc-widgets";

@Component({
    standalone: true,
    selector: "lol-player-presentation",
    imports: [PresentationComponent],
    templateUrl: "./player-presentation.component.html",
})
export class PlayerPresentationComponent {
    public readonly text = input<string | null>(null);
    public readonly editing = input(false);
    public readonly saving = input(false);
    public readonly emptyLabel = input(
        $localize`:@@lol.player.noPresentation:This player has not written a presentation yet.`,
    );

    public readonly save = output<string | null>();
    public readonly cancel = output<void>();

    protected readonly labels = computed<PresentationLabels>(() => ({
        empty: this.emptyLabel(),
        placeholder: $localize`:@@lol.player.presentation.placeholder:Tell others about yourself…`,
        cancel: $localize`:@@lol.player.presentation.cancel:Cancel`,
        save: $localize`:@@lol.player.presentation.save:Save`,
    }));
}
