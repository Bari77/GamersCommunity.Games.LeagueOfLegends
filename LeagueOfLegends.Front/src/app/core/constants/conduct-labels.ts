import { ConductLabels } from "@gamerscommunity-dev/gc-ui";

/** Translations of the dialog that asks which rule a content breaks. */
export function conductLabels(): ConductLabels {
    return {
        rules: {
            harassment: $localize`:@@lol.conduct.rules.harassment:Insults, threats or harassment`,
            hate: $localize`:@@lol.conduct.rules.hate:Hateful or discriminatory content`,
            sexual: $localize`:@@lol.conduct.rules.sexual:Sexual content or danger for a minor`,
            privacy: $localize`:@@lol.conduct.rules.privacy:Private information`,
            spam: $localize`:@@lol.conduct.rules.spam:Spam, scam or advertising`,
            cheating: $localize`:@@lol.conduct.rules.cheating:Cheating or account selling`,
            rights: $localize`:@@lol.conduct.rules.rights:Stolen content or identity`,
            illegal: $localize`:@@lol.conduct.rules.illegal:Other illegal content`,
        },
        report: {
            heading: $localize`:@@lol.conduct.report.heading:Report this content`,
            ruleLegend: $localize`:@@lol.conduct.report.ruleLegend:What is the problem?`,
            textLabel: $localize`:@@lol.conduct.report.textLabel:Details (optional)`,
            textHint: $localize`:@@lol.conduct.report.textHint:By sending this, you confirm in good faith that it is accurate. The reported person is not told who you are.`,
            submit: $localize`:@@lol.conduct.report.submit:Send the report`,
        },
        removal: {
            heading: $localize`:@@lol.conduct.removal.heading:Delete this content`,
            ruleLegend: $localize`:@@lol.conduct.removal.ruleLegend:Broken rule`,
            textLabel: $localize`:@@lol.conduct.removal.textLabel:Explanation for the author`,
            textHint: $localize`:@@lol.conduct.removal.textHint:The author will read this text. Do not name the person who reported the content.`,
            submit: $localize`:@@lol.conduct.removal.submit:Delete and tell the author`,
        },
        cancel: $localize`:@@lol.conduct.cancel:Cancel`,
    };
}
