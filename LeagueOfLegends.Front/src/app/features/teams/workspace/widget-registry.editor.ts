import { Type } from "@angular/core";
import { gameWorkspaceRegistry } from "./widget-catalog";

/** Loaded by @gamerscommunity-dev/gc-workspace-editor only — never imported from the game bootstrap. */
export const gameWorkspaceEditorRegistry = {
    ...gameWorkspaceRegistry,
    loadTemplateHost: (): Promise<Type<unknown>> =>
        import("./widget-template-host.component").then((module) => module.LolTeamWidgetTemplateHostComponent),
};
