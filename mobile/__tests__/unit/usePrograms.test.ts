// Unit tests for usePrograms (login and fetch faked).
import { act, renderHook, waitFor } from "@testing-library/react-native";
import { usePrograms } from "../../hooks/usePrograms";
import { useAuth } from "../../context/auth";
import { mockBackend } from "../helpers/fakeBackend";

jest.mock("../../context/auth", () => ({ useAuth: jest.fn() }));
const mockUseAuth = useAuth as jest.Mock;

const pushDay = { id: "1", name: "Push Day", exercises: ["7", "8"] };

beforeEach(() => {
  jest.clearAllMocks();
  mockUseAuth.mockReturnValue({ token: "test-token" });
  jest.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => jest.restoreAllMocks());

it("loads programs on mount", async () => {
  mockBackend({ "GET /api/exercises/getPrograms": () => ({ body: [pushDay] }) });
  const { result } = await renderHook(() => usePrograms());

  await waitFor(() => expect(result.current.programs).toEqual([pushDay]));
});

it("keeps the list empty when loading fails", async () => {
  mockBackend({ "GET /api/exercises/getPrograms": () => ({ status: 500 }) });
  const { result } = await renderHook(() => usePrograms());
  await act(async () => {});

  expect(result.current.programs).toEqual([]);
});

it("saves a program, reloads the list and returns true", async () => {
  let programs: typeof pushDay[] = [];
  const backend = mockBackend({
    "GET /api/exercises/getPrograms": () => ({ body: programs }),
    "POST /api/exercises/saveProgram": () => { programs = [pushDay]; return { status: 200 }; },
  });
  const { result } = await renderHook(() => usePrograms());

  let ok = false;
  await act(async () => { ok = await result.current.saveProgram("Push Day", [7, 8]); });

  expect(ok).toBe(true);
  expect(backend.callsTo("POST", "/api/exercises/saveProgram")[0].body).toEqual({ name: "Push Day", exerciseIds: [7, 8] });
  expect(result.current.programs).toEqual([pushDay]);
});

it("returns false when saving fails", async () => {
  mockBackend({
    "GET /api/exercises/getPrograms": () => ({ body: [] }),
    "POST /api/exercises/saveProgram": () => ({ status: 500 }),
  });
  const { result } = await renderHook(() => usePrograms());

  let ok = true;
  await act(async () => { ok = await result.current.saveProgram("Push Day", [7]); });

  expect(ok).toBe(false);
});

it("deletes a program and reloads the list", async () => {
  let programs = [pushDay];
  const backend = mockBackend({
    "GET /api/exercises/getPrograms": () => ({ body: programs }),
    "DELETE /api/exercises/deleteProgram/": () => { programs = []; return { status: 200 }; },
  });
  const { result } = await renderHook(() => usePrograms());
  await waitFor(() => expect(result.current.programs).toHaveLength(1));

  await act(async () => { await result.current.deleteProgram("1"); });

  expect(backend.callsTo("DELETE", "/api/exercises/deleteProgram/1")).toHaveLength(1);
  expect(result.current.programs).toEqual([]);
});
