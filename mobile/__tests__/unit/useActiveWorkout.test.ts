// Unit tests for useActiveWorkout (login, fetch and storage faked).
import { act, renderHook, waitFor } from "@testing-library/react-native";
import AsyncStorage from "@react-native-async-storage/async-storage";
import { useActiveWorkout, libraryIdOf } from "../../hooks/useActiveWorkout";
import { useAuth } from "../../context/auth";
import { LibraryExercise } from "../../types/workout";
import { mockBackend, pressAlertButton, spyOnAlert } from "../helpers/fakeBackend";

jest.mock("../../context/auth", () => ({ useAuth: jest.fn() }));
const mockUseAuth = useAuth as jest.Mock;

const USER = { id: 1, fullName: "Test User", username: "tester" };
const SESSION_KEY = "activeWorkout_1";
const HOUR = 1000 * 60 * 60;

const bench: LibraryExercise = { id: "7", name: "Bench Press", muscleGroup: "Chest", notes: "" };
const squat: LibraryExercise = { id: "9", name: "Squat", muscleGroup: "Quads", notes: "" };

// Last time: bench 80x5 then 85x3. Squat has no history.
const historyRoutes = {
  "GET /api/exercises/getLastExerciseData/7": () => ({ body: { sets: [{ kg: 80, reps: 5 }, { kg: 85, reps: 3 }] } }),
  "GET /api/exercises/getLastExerciseData/9": () => ({ body: { sets: [] } }),
};

let alertSpy: jest.SpyInstance;

beforeEach(async () => {
  await AsyncStorage.clear();
  jest.clearAllMocks();
  mockUseAuth.mockReturnValue({ token: "test-token", user: USER });
  alertSpy = spyOnAlert();
  jest.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => jest.restoreAllMocks());

// Renders the hook and waits until the saved workout is loaded.
async function renderWorkout() {
  const hook = await renderHook(() => useActiveWorkout());
  await waitFor(() => expect(AsyncStorage.getItem).toHaveBeenCalledWith(SESSION_KEY));
  await act(async () => {});
  return hook;
}

describe("libraryIdOf", () => {
  it("returns the library id from a card id", () => {
    expect(libraryIdOf({ id: "7-1732790000000", name: "", muscleGroup: "", notes: "", sets: [] })).toBe(7);
  });
});

describe("adding exercises", () => {
  it("prefills one set per set from last time, with last kg/reps", async () => {
    const backend = mockBackend(historyRoutes);
    const { result } = await renderWorkout();

    let added = false;
    await act(async () => { added = await result.current.addFromLibrary(bench); });

    expect(added).toBe(true);
    const [card] = result.current.exercises;
    expect(card.name).toBe("Bench Press");
    expect(libraryIdOf(card)).toBe(7);
    expect(card.sets.map(s => [s.weight, s.reps, s.lastKg, s.lastReps])).toEqual([
      ["", "", 80, 5],
      ["", "", 85, 3],
    ]);
    expect(backend.calls[0].headers.Authorization).toBe("Bearer test-token");
  });

  it("starts with one empty set when there is no history", async () => {
    mockBackend(historyRoutes);
    const { result } = await renderWorkout();

    await act(async () => { await result.current.addFromLibrary(squat); });

    expect(result.current.exercises[0].sets).toHaveLength(1);
    expect(result.current.exercises[0].sets[0].lastKg).toBeUndefined();
    expect(result.current.exercises[0].lastSets).toBeUndefined();
  });

  it("still adds the exercise with one empty set when the history request fails", async () => {
    mockBackend({ "GET /api/exercises/getLastExerciseData/": () => { throw new Error("offline"); } });
    const { result } = await renderWorkout();

    await act(async () => { await result.current.addFromLibrary(bench); });

    expect(result.current.exercises).toHaveLength(1);
    expect(result.current.exercises[0].sets).toHaveLength(1);
  });

  it("refuses a duplicate, unless the duplicate check is skipped", async () => {
    mockBackend(historyRoutes);
    const { result } = await renderWorkout();

    await act(async () => { await result.current.addFromLibrary(bench); });
    let second = true;
    await act(async () => { second = await result.current.addFromLibrary(bench); });
    expect(second).toBe(false);
    expect(result.current.exercises).toHaveLength(1);

    await act(async () => { await result.current.addFromLibrary(bench, true); });
    expect(result.current.exercises).toHaveLength(2);
  });

  it("puts the newest exercise first", async () => {
    mockBackend(historyRoutes);
    const { result } = await renderWorkout();

    await act(async () => { await result.current.addFromLibrary(bench); });
    await act(async () => { await result.current.addFromLibrary(squat); });

    expect(result.current.exercises.map(e => e.name)).toEqual(["Squat", "Bench Press"]);
  });
});

describe("editing sets", () => {
  async function workoutWithBench() {
    mockBackend(historyRoutes);
    const hook = await renderWorkout();
    await act(async () => { await hook.result.current.addFromLibrary(bench); });
    return hook;
  }

  it("updates weight and reps of one set", async () => {
    const { result } = await workoutWithBench();
    const ex = result.current.exercises[0];

    await act(async () => {
      result.current.updateSet(ex.id, ex.sets[0].id, "weight", "82,5");
      result.current.updateSet(ex.id, ex.sets[0].id, "reps", "5");
    });

    // Both updates are kept.
    expect(result.current.exercises[0].sets[0]).toMatchObject({ weight: "82,5", reps: "5" });
    expect(result.current.exercises[0].sets[1]).toMatchObject({ weight: "", reps: "" });
  });

  it("re-matches last time values by position after removing a set", async () => {
    const { result } = await workoutWithBench();
    const ex = result.current.exercises[0];

    await act(async () => { result.current.removeSet(ex.id, ex.sets[0].id); });

    // The remaining set is now set 1, so it gets last time's set 1.
    expect(result.current.exercises[0].sets).toHaveLength(1);
    expect(result.current.exercises[0].sets[0]).toMatchObject({ lastKg: 80, lastReps: 5 });
  });

  it("gives a new set the last time values for its position", async () => {
    const { result } = await workoutWithBench();
    const ex = result.current.exercises[0];

    await act(async () => { result.current.removeSet(ex.id, ex.sets[1].id); });
    await act(async () => { result.current.addSet(ex.id); });

    expect(result.current.exercises[0].sets[1]).toMatchObject({ weight: "", reps: "", lastKg: 85, lastReps: 3 });
  });

  it("leaves last time empty for sets beyond what was done last time", async () => {
    const { result } = await workoutWithBench();
    const ex = result.current.exercises[0];

    await act(async () => { result.current.addSet(ex.id); });

    expect(result.current.exercises[0].sets).toHaveLength(3);
    expect(result.current.exercises[0].sets[2].lastKg).toBeUndefined();
  });

  it("updates notes", async () => {
    const { result } = await workoutWithBench();

    await act(async () => { result.current.updateNotes(result.current.exercises[0].id, "Felt strong"); });

    expect(result.current.exercises[0].notes).toBe("Felt strong");
  });

  it("removes an exercise and clears the workout", async () => {
    const { result } = await workoutWithBench();
    await act(async () => { await result.current.addFromLibrary(squat); });

    await act(async () => { result.current.removeExercise(result.current.exercises[0].id); });
    expect(result.current.exercises.map(e => e.name)).toEqual(["Bench Press"]);

    await act(async () => { result.current.clear(); });
    expect(result.current.exercises).toEqual([]);
  });
});

describe("keeping the workout across app restarts", () => {
  const storeWorkout = (hoursAgo: number) =>
    AsyncStorage.setItem(SESSION_KEY, JSON.stringify({
      exercises: [{ id: "7-1", name: "Bench Press", muscleGroup: "Chest", notes: "", sets: [] }],
      savedAt: Date.now() - hoursAgo * HOUR,
    }));

  it("restores a recent workout without asking", async () => {
    await storeWorkout(1);
    const { result } = await renderWorkout();

    await waitFor(() => expect(result.current.exercises).toHaveLength(1));
    expect(alertSpy).not.toHaveBeenCalled();
  });

  it("asks before restoring a workout older than 12 hours, and restores on Continue", async () => {
    await storeWorkout(13);
    const { result } = await renderWorkout();

    expect(alertSpy).toHaveBeenCalledWith("Continue Workout?", expect.any(String), expect.any(Array));
    expect(result.current.exercises).toEqual([]);

    await pressAlertButton(alertSpy, "Continue Workout?", "Continue");
    expect(result.current.exercises).toHaveLength(1);
  });

  it("keeps the old workout stored while the question is open", async () => {
    await storeWorkout(13);
    await renderWorkout();

    expect(await AsyncStorage.getItem(SESSION_KEY)).not.toBeNull();
  });

  it("drops the old workout on Start New", async () => {
    await storeWorkout(13);
    const { result } = await renderWorkout();

    await pressAlertButton(alertSpy, "Continue Workout?", "Start New");

    expect(result.current.exercises).toEqual([]);
    await waitFor(async () => expect(await AsyncStorage.getItem(SESSION_KEY)).toBeNull());
  });

  it("stores every change under the user's key", async () => {
    mockBackend(historyRoutes);
    const { result } = await renderWorkout();

    await act(async () => { await result.current.addFromLibrary(bench); });

    const stored = JSON.parse((await AsyncStorage.getItem(SESSION_KEY))!);
    expect(stored.exercises.map((e: { name: string }) => e.name)).toEqual(["Bench Press"]);
  });

  it("does not touch storage before the user is known", async () => {
    mockUseAuth.mockReturnValue({ token: null, user: null });
    await renderHook(() => useActiveWorkout());
    await act(async () => {});

    expect(AsyncStorage.getItem).not.toHaveBeenCalled();
    expect(AsyncStorage.setItem).not.toHaveBeenCalled();
    expect(AsyncStorage.removeItem).not.toHaveBeenCalled();
  });
});

describe("saving the workout", () => {
  it("sends the workout with numbers parsed, then clears it", async () => {
    const backend = mockBackend({ ...historyRoutes, "POST /api/exercises/saveWorkout": () => ({ status: 200 }) });
    const { result } = await renderWorkout();
    await act(async () => { await result.current.addFromLibrary(squat); });
    const ex = result.current.exercises[0];
    await act(async () => {
      result.current.updateSet(ex.id, ex.sets[0].id, "weight", "102,5");
      result.current.updateSet(ex.id, ex.sets[0].id, "reps", "5");
      result.current.updateNotes(ex.id, "Deep");
    });

    let saved = false;
    await act(async () => { saved = await result.current.saveWorkout(); });

    expect(saved).toBe(true);
    expect(backend.callsTo("POST", "/api/exercises/saveWorkout")[0].body).toEqual({
      name: "My Workout",
      exercises: [{ exerciseId: 9, notes: "Deep", sets: [{ kg: 102.5, reps: 5 }] }],
    });
    expect(result.current.exercises).toEqual([]);
    expect(await AsyncStorage.getItem(SESSION_KEY)).toBeNull();
  });

  it("keeps the workout and returns false when the server fails", async () => {
    mockBackend({ ...historyRoutes, "POST /api/exercises/saveWorkout": () => ({ status: 500, body: "db down" }) });
    const { result } = await renderWorkout();
    await act(async () => { await result.current.addFromLibrary(squat); });

    let saved = true;
    await act(async () => { saved = await result.current.saveWorkout(); });

    expect(saved).toBe(false);
    expect(result.current.exercises).toHaveLength(1);
  });
});
