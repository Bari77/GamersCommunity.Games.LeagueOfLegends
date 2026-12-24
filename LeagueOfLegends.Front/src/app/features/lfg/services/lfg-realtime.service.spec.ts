import { fakeAsync, flushMicrotasks, TestBed, tick } from "@angular/core/testing";
import * as signalR from "@microsoft/signalr";
import { LFG_CONNECT_TIMEOUT_MS, LfgRealtimeHandler } from "@gamerscommunity-dev/gc-widgets";
import { LfgRealtimeService } from "./lfg-realtime.service";

class FakeConnection {
    public state = signalR.HubConnectionState.Disconnected;
    public succeed!: () => void;
    public fail!: () => void;

    public on(): void {}
    public onreconnected(): void {}
    public onclose(): void {}

    public start(): Promise<void> {
        this.state = signalR.HubConnectionState.Connecting;
        return new Promise((resolve, reject) => {
            this.succeed = (): void => {
                this.state = signalR.HubConnectionState.Connected;
                resolve();
            };
            this.fail = (): void => {
                this.state = signalR.HubConnectionState.Disconnected;
                reject(new Error("refused"));
            };
        });
    }

    public async stop(): Promise<void> {
        this.fail();
    }
}

describe("LfgRealtimeService", () => {
    let service: LfgRealtimeService;
    let connections: FakeConnection[];
    const first: LfgRealtimeHandler = { created: (): void => {}, deleted: (): void => {} };
    const second: LfgRealtimeHandler = { created: (): void => {}, deleted: (): void => {} };

    beforeEach(() => {
        connections = [];
        spyOn(signalR.HubConnectionBuilder.prototype, "build").and.callFake(() => {
            const connection = new FakeConnection();
            connections.push(connection);
            return connection as unknown as signalR.HubConnection;
        });
        TestBed.configureTestingModule({ providers: [LfgRealtimeService] });
        service = TestBed.inject(LfgRealtimeService);
    });

    it("is connecting, not offline, until the server answers", fakeAsync(() => {
        expect(service.status()).toBe("connecting");
        void service.connect(first);
        tick(LFG_CONNECT_TIMEOUT_MS - 1);
        expect(service.status()).toBe("connecting");

        connections[0].succeed();
        flushMicrotasks();
        expect(service.status()).toBe("connected");
    }));

    it("is offline as soon as the server refuses", fakeAsync(() => {
        void service.connect(first);
        connections[0].fail();
        flushMicrotasks();
        expect(service.status()).toBe("offline");
    }));

    it("is offline past the deadline, and connected if the server answers later", fakeAsync(() => {
        void service.connect(first);
        tick(LFG_CONNECT_TIMEOUT_MS);
        expect(service.status()).toBe("offline");

        connections[0].succeed();
        flushMicrotasks();
        expect(service.status()).toBe("connected");
    }));

    it("shares one connection between both chats", fakeAsync(() => {
        void service.connect(first);
        void service.connect(second);
        expect(connections.length).toBe(1);

        void service.disconnect(first);
        connections[0].succeed();
        flushMicrotasks();
        expect(service.status()).toBe("connected");
    }));

    it("ignores the connection of a page that was left", fakeAsync(() => {
        void service.connect(first);
        void service.disconnect(first);
        void service.connect(second);
        flushMicrotasks();
        expect(connections.length).toBe(2);
        expect(service.status()).toBe("connecting");

        connections[1].succeed();
        flushMicrotasks();
        expect(service.status()).toBe("connected");
    }));
});
