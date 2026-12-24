/// <reference types="@angular/localize" />

import { Component, inject } from "@angular/core";
import { RouterOutlet } from "@angular/router";
import { PLAYGROUND_BANNER } from "@gamerscommunity-dev/gc-playground";
import {
    PlaygroundContextBarComponent,
    PlaygroundContextBarLabels,
    PlaygroundHeaderComponent,
} from "@gamerscommunity-dev/gc-playground/components";
import { LOL_GAME_URL } from "@core/constants/game.constants";
import { GameMembershipStore } from "@core/stores/game-membership.store";
import { NbLayoutModule } from "@nebular/theme";
import { environment } from "../environments/environment";

@Component({
    selector: "lol-root",
    standalone: true,
    imports: [RouterOutlet, NbLayoutModule, PlaygroundContextBarComponent, PlaygroundHeaderComponent],
    templateUrl: "./app.component.html",
})
export class AppComponent {
    protected readonly gameUrl = LOL_GAME_URL;
    protected readonly contextBarLabels: PlaygroundContextBarLabels = {
        home: $localize`:@@lol.playground.breadcrumb.home:Home`,
        sections: $localize`:@@lol.playground.nav.sections:Game sections`,
    };
    protected readonly mark = environment.useMocks
        ? PLAYGROUND_BANNER
        : $localize`:@@lol.playground.banner:League of Legends`;
    protected readonly membership = inject(GameMembershipStore);
}
