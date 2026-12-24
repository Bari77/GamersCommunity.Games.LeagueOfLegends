import { Component } from "@angular/core";
import { RouterOutlet } from "@angular/router";

/** Wraps every page of the game with the notice its publisher asks for. */
@Component({
    standalone: true,
    selector: "lol-game-layout",
    imports: [RouterOutlet],
    templateUrl: "./game-layout.component.html",
    styleUrl: "./game-layout.component.scss",
})
export class GameLayoutComponent {}
