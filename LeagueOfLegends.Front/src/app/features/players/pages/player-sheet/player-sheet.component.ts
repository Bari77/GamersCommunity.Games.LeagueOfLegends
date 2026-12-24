import { Component, computed, inject, input, resource } from "@angular/core";
import { ActivatedRoute } from "@angular/router";
import {
    PlayerSheetComponent as GcPlayerSheetComponent,
    PlayerSheetWidgetsDirective,
    WidgetWorkspace,
} from "@gamerscommunity-dev/gc-widgets";
import defaultLayout from "../../../../../../config/player/workspace.default.json";
import { PlayerMediaStores } from "@features/media/stores/player-media-stores";
import { PlayerOptions } from "@features/players/models/player-options.model";
import { PlayersService } from "@features/players/services/players.service";
import {
    PLAYER_PAGE_VISIBILITY_OPTIONS,
    PLAYER_WIDGET_CATALOG,
    PLAYER_WORKSPACE_COLUMNS,
    PLAYER_WORKSPACE_ROW_HEIGHT,
} from "@features/players/workspace/widget-catalog";
import { LolWidgetTemplateHostComponent } from "@features/players/workspace/widget-template-host.component";
import { firstValueFrom } from "rxjs";
import { PLAYER_SHEET_LABELS } from "./player-sheet-labels";

/** The sheet itself comes from gc-widgets; this page brings the widgets, texts and colors of the game. */
@Component({
    standalone: true,
    selector: "lol-player-sheet",
    imports: [GcPlayerSheetComponent, PlayerSheetWidgetsDirective, LolWidgetTemplateHostComponent],
    providers: [PlayerMediaStores],
    templateUrl: "./player-sheet.component.html",
    styleUrl: "./player-sheet.component.scss",
})
export class PlayerSheetComponent {
    public readonly publicId = input("");

    protected readonly sheetId = computed(() => this.publicId() || this.route.snapshot.paramMap.get("publicId") || "");

    protected readonly labels = PLAYER_SHEET_LABELS;
    protected readonly catalog = PLAYER_WIDGET_CATALOG;
    protected readonly columns = PLAYER_WORKSPACE_COLUMNS;
    protected readonly rowHeight = PLAYER_WORKSPACE_ROW_HEIGHT;
    protected readonly pageVisibilityOptions = PLAYER_PAGE_VISIBILITY_OPTIONS;
    protected readonly defaultLayout = defaultLayout as WidgetWorkspace;

    protected readonly players = inject(PlayersService);

    protected readonly options = resource({
        loader: () => firstValueFrom(this.players.options()),
        defaultValue: undefined as PlayerOptions | undefined,
    });

    private readonly route = inject(ActivatedRoute);
}
