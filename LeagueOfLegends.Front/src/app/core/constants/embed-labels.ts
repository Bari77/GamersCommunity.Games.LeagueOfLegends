import { EmbedLabels } from "@gamerscommunity-dev/gc-widgets";

/** Texts shown before a video of another site loads. */
export function embedLabels(): EmbedLabels {
    return {
        heading: $localize`:@@lol.embed.heading:{provider} video`,
        notice: $localize`:@@lol.embed.notice:Playing it sends your IP address to {provider}, which may set trackers.`,
        policy: $localize`:@@lol.embed.policy:Its rules`,
        play: $localize`:@@lol.embed.play:Play the video`,
        always: $localize`:@@lol.embed.always:Always load {provider} on this device`,
        askAgain: $localize`:@@lol.embed.askAgain:Ask again before loading {provider}`,
    };
}
