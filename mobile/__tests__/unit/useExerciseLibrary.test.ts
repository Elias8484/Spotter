// Unit tests for useExerciseLibrary (login and fetch faked).
import { act, renderHook, waitFor } from "@testing-library/react-native";
import { useExerciseLibrary } from "../../hooks/useExerciseLibrary";
import { useAuth } from "../../context/auth";
import { mockBackend } from "../helpers/fakeBackend";

jest.mock("../../context/auth", () => ({ useAuth: jest.fn() }));
const mockUseAuth = useAuth as jest.Mock;

const bench = { id: "7", name: "Bench Press", muscleGroup: "Chest", notes: "" };

beforeEach(() => {
  jest.clearAllMocks();
  mockUseAuth.mockReturnValue({ token: "test-token" });
  jest.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => jest.restoreAllMocks());

it("loads the library on mount with the user's token", async () => {
  const backend = mockBackend({ "GET /api/exercises/getExercises": () => ({ body: [bench] }) });
  const { result } = await renderHook(() => useExerciseLibrary());

  await waitFor(() => expect(result.current.exercises).toEqual([bench]));
  expect(backend.calls[0].headers.Authorization).toBe("Bearer test-token");
});

it("does not call the API without a token", async () => {
  mockUseAuth.mockReturnValue({ token: null });
  const backend = mockBackend({});
  await renderHook(() => useExerciseLibrary());
  await act(async () => {});

  expect(backend.fetchMock).not.toHaveBeenCalled();
});

it("creates an exercise, returns it, and reloads the list", async () => {
  let library = [bench];
  const backend = mockBackend({
    "GET /api/exercises/getExercises": () => ({ body: library }),
    "POST /api/exercises/createNewExercise": body => {
      const created = { id: 12, name: body.name, muscleGroup: body.muscleGroup };
      library = [...library, { ...created, id: "12", notes: "" }];
      return { body: created };
    },
  });
  const { result } = await renderHook(() => useExerciseLibrary());

  let created;
  await act(async () => { created = await result.current.createExercise("Dips", "Triceps"); });

  expect(created).toEqual({ id: "12", name: "Dips", muscleGroup: "Triceps", notes: "" });
  expect(backend.callsTo("POST", "/api/exercises/createNewExercise")[0].body).toEqual({ name: "Dips", muscleGroup: "Triceps" });
  expect(result.current.exercises.map(e => e.name)).toEqual(["Bench Press", "Dips"]);
});

it("sends 'None' when no muscle group is picked", async () => {
  const backend = mockBackend({
    "GET /api/exercises/getExercises": () => ({ body: [] }),
    "POST /api/exercises/createNewExercise": () => ({ body: { id: 1, name: "Plank", muscleGroup: "None" } }),
  });
  const { result } = await renderHook(() => useExerciseLibrary());

  await act(async () => { await result.current.createExercise("Plank", ""); });

  expect(backend.callsTo("POST", "/api/exercises/createNewExercise")[0].body.muscleGroup).toBe("None");
});

it("throws the server's plain-text message when creating fails", async () => {
  mockBackend({
    "GET /api/exercises/getExercises": () => ({ body: [] }),
    "POST /api/exercises/createNewExercise": () => ({ status: 400, body: "Exercise already exists" }),
  });
  const { result } = await renderHook(() => useExerciseLibrary());

  await expect(result.current.createExercise("Bench Press", "Chest")).rejects.toThrow("Exercise already exists");
});

it("deletes an exercise and reloads the list", async () => {
  let library = [bench];
  const backend = mockBackend({
    "GET /api/exercises/getExercises": () => ({ body: library }),
    "DELETE /api/exercises/deleteExercise/": () => { library = []; return { status: 200 }; },
  });
  const { result } = await renderHook(() => useExerciseLibrary());
  await waitFor(() => expect(result.current.exercises).toHaveLength(1));

  await act(async () => { await result.current.deleteExercise("7"); });

  expect(backend.callsTo("DELETE", "/api/exercises/deleteExercise/7")).toHaveLength(1);
  expect(result.current.exercises).toEqual([]);
});
