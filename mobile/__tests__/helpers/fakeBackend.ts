// Fake backend: replaces fetch and answers by "METHOD /path" route. A route also matches longer paths.
import { Alert } from "react-native";
import { act } from "@testing-library/react-native";

type Reply = { status?: number; body?: unknown };
type Handler = (body: any, path: string) => Reply | Promise<Reply>;
export type Routes = Record<string, Handler>;

export type Call = { method: string; path: string; body: any; headers: Record<string, string> };

export function mockBackend(routes: Routes) {
  const calls: Call[] = [];

  const fetchMock = jest.fn(async (url: string, init: RequestInit = {}) => {
    const method = (init.method ?? "GET").toUpperCase();
    const path = url.slice(url.indexOf("/api/"));
    const body = typeof init.body === "string" ? JSON.parse(init.body) : undefined;
    calls.push({ method, path, body, headers: (init.headers ?? {}) as Record<string, string> });

    // The most specific route wins.
    const key = Object.keys(routes)
      .filter(k => {
        const [m, p] = k.split(" ");
        return m === method && path.startsWith(p);
      })
      .sort((a, b) => b.length - a.length)[0];

    const { status = 200, body: replyBody = null } = key ? await routes[key](body, path) : { status: 404 };
    const text = typeof replyBody === "string" ? replyBody : JSON.stringify(replyBody);
    return {
      ok: status >= 200 && status < 300,
      status,
      headers: { get: () => null },
      json: async () => JSON.parse(text),
      text: async () => text,
    } as unknown as Response;
  });

  globalThis.fetch = fetchMock as unknown as typeof fetch;

  return {
    fetchMock,
    calls,
    callsTo: (method: string, path: string) => calls.filter(c => c.method === method && c.path.startsWith(path)),
  };
}

// Presses a button in the latest alert with this title.
export async function pressAlertButton(alertSpy: jest.SpyInstance, title: string, buttonText: string) {
  const call = [...alertSpy.mock.calls].reverse().find(c => c[0] === title);
  if (!call) throw new Error(`No alert titled "${title}" was shown`);
  const button = (call[2] ?? []).find((b: { text: string }) => b.text === buttonText);
  if (!button) throw new Error(`Alert "${title}" has no "${buttonText}" button`);
  await act(async () => { await button.onPress?.(); });
}

export const spyOnAlert = () => jest.spyOn(Alert, "alert").mockImplementation(() => {});
