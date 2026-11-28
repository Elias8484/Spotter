// Integration tests for the workout screen. Only the backend, device storage and alerts are faked.
import { render, screen, userEvent, waitFor } from "@testing-library/react-native";
import AsyncStorage from "@react-native-async-storage/async-storage";
import WorkoutScreen from "../../app/(tabs)/workout";
import { GestureHandlerRootView } from "react-native-gesture-handler";
import { AuthProvider } from "../../context/auth";
import { mockBackend, pressAlertButton, spyOnAlert, Routes } from "../helpers/fakeBackend";

const USER = { id: 1, fullName: "Test User", username: "tester" };

// A logged-in user.
jest.mock("expo-secure-store", () => ({
  getItemAsync: jest.fn(async (key: string) =>
    key === "token" ? "test-token" : key === "user" ? JSON.stringify({ id: 1, fullName: "Test User", username: "tester" }) : null
  ),
  setItemAsync: jest.fn(),
  deleteItemAsync: jest.fn(),
}));

const LIBRARY = [
  { id: "7", name: "Bench Press", muscleGroup: "Chest", notes: "" },
  { id: "9", name: "Squat", muscleGroup: "Quads", notes: "" },
];
const PROGRAMS = [{ id: "1", name: "Push Day", exercises: ["7", "9"] }];

// Last time: bench 80x5 then 85x3. Squat has no history.
const defaultRoutes: Routes = {
  "GET /api/exercises/getExercises": () => ({ body: LIBRARY }),
  "GET /api/exercises/getPrograms": () => ({ body: PROGRAMS }),
  "GET /api/exercises/getLastExerciseData/7": () => ({ body: { sets: [{ kg: 80, reps: 5 }, { kg: 85, reps: 3 }] } }),
  "GET /api/exercises/getLastExerciseData/9": () => ({ body: { sets: [] } }),
  "POST /api/exercises/saveWorkout": () => ({ status: 200 }),
  "POST /api/exercises/saveProgram": () => ({ status: 200 }),
};

const EMPTY_TEXT = "Add an exercise to start your workout.";

let alertSpy: jest.SpyInstance;
let user: ReturnType<typeof userEvent.setup>;

beforeEach(async () => {
  await AsyncStorage.clear();
  jest.clearAllMocks();
  alertSpy = spyOnAlert();
  jest.spyOn(console, "error").mockImplementation(() => {});
  user = userEvent.setup();
});

afterEach(() => jest.restoreAllMocks());

async function renderScreen(routes: Routes = {}) {
  const backend = mockBackend({ ...defaultRoutes, ...routes });
  // Same providers as app/_layout.tsx.
  await render(
    <GestureHandlerRootView style={{ flex: 1 }}>
      <AuthProvider>
        <WorkoutScreen />
      </AuthProvider>
    </GestureHandlerRootView>
  );
  await waitFor(() => expect(backend.callsTo("GET", "/api/exercises/getExercises")).toHaveLength(1));
  return backend;
}

async function addFromLibrary(name: string) {
  await user.press(screen.getByText("Exercises"));
  await user.press(await screen.findByText(name));
  await waitFor(() => expect(screen.queryByPlaceholderText("Search exercises...")).not.toBeOnTheScreen());
}

// Weight and reps inputs, found by their number placeholders.
const weightInputs = () => screen.getAllByPlaceholderText(/^\d+$/).filter((_, i) => i % 2 === 0);
const repsInputs = () => screen.getAllByPlaceholderText(/^\d+$/).filter((_, i) => i % 2 === 1);

describe("opening the screen", () => {
  it("shows the empty state and loads library and programs with the stored token", async () => {
    const backend = await renderScreen();

    expect(screen.getByText(EMPTY_TEXT)).toBeOnTheScreen();
    expect(screen.queryByText("Save Workout")).not.toBeOnTheScreen();
    await waitFor(() => expect(backend.callsTo("GET", "/api/exercises/getPrograms")).toHaveLength(1));
    expect(backend.calls.every(c => c.headers.Authorization === "Bearer test-token")).toBe(true);
  });

  it("restores an unfinished workout from the device", async () => {
    await AsyncStorage.setItem(`activeWorkout_${USER.id}`, JSON.stringify({
      exercises: [{ id: "9-1", name: "Squat", muscleGroup: "Quads", notes: "", sets: [{ id: "s1", weight: "100", reps: "5" }] }],
      savedAt: Date.now(),
    }));
    await renderScreen();

    expect(await screen.findByText("Squat")).toBeOnTheScreen();
    expect(screen.getByDisplayValue("100")).toBeOnTheScreen();
    expect(screen.queryByText(EMPTY_TEXT)).not.toBeOnTheScreen();
  });
});

describe("building a workout", () => {
  it("adds a library exercise with last time's sets as placeholders", async () => {
    await renderScreen();
    await addFromLibrary("Bench Press");

    expect(screen.getByText("Bench Press")).toBeOnTheScreen();
    expect(screen.getByPlaceholderText("80")).toBeOnTheScreen();
    expect(screen.getByPlaceholderText("85")).toBeOnTheScreen();
    expect(screen.getByText("Save Workout")).toBeOnTheScreen();
  });

  it("warns instead of adding the same exercise twice", async () => {
    await renderScreen();
    await addFromLibrary("Bench Press");

    await user.press(screen.getByText("Exercises"));
    await user.press(screen.getAllByText("Bench Press").at(-1)!);

    await waitFor(() => expect(alertSpy).toHaveBeenCalledWith("Duplicate Exercise", expect.any(String)));
    expect(screen.getAllByPlaceholderText("80")).toHaveLength(1);
  });

  it("shows the trend against last time while typing", async () => {
    await renderScreen();
    await addFromLibrary("Bench Press");

    await user.type(screen.getByPlaceholderText("80"), "90");
    await user.type(repsInputs()[0], "5");

    expect(await screen.findByText("↑12.5%")).toBeOnTheScreen();
  });

  it("adds and removes sets", async () => {
    await renderScreen();
    await addFromLibrary("Bench Press");
    expect(weightInputs()).toHaveLength(2);

    await user.press(screen.getByRole("button", { name: "Add set to Bench Press" }));
    expect(weightInputs()).toHaveLength(3);

    await user.press(screen.getByRole("button", { name: "Remove set 1" }));
    expect(weightInputs()).toHaveLength(2);
  });

  it("creates a new exercise and adds it to the workout", async () => {
    const backend = await renderScreen({
      "POST /api/exercises/createNewExercise": body => ({ body: { id: 12, name: body.name, muscleGroup: body.muscleGroup } }),
    });

    await user.press(screen.getByRole("button", { name: "Create exercise" }));
    await user.type(await screen.findByPlaceholderText("Exercise Name"), "Dips");
    await user.press(screen.getByText("Triceps"));
    await user.press(screen.getByText("Save & Add"));

    expect(await screen.findByText("Dips")).toBeOnTheScreen();
    expect(backend.callsTo("POST", "/api/exercises/createNewExercise")[0].body).toEqual({ name: "Dips", muscleGroup: "Triceps" });
  });

  it("shows the server's message when creating an exercise fails", async () => {
    await renderScreen({
      "POST /api/exercises/createNewExercise": () => ({ status: 400, body: "Exercise already exists" }),
    });

    await user.press(screen.getByRole("button", { name: "Create exercise" }));
    await user.type(await screen.findByPlaceholderText("Exercise Name"), "Bench Press");
    await user.press(screen.getByText("Save & Add"));

    await waitFor(() => expect(alertSpy).toHaveBeenCalledWith("Error", "Exercise already exists"));
  });

  it("removes an exercise from the options menu", async () => {
    await renderScreen();
    await addFromLibrary("Bench Press");

    await user.press(screen.getByRole("button", { name: "Options for Bench Press" }));
    await user.press(await screen.findByText("Remove Exercise"));

    expect(await screen.findByText(EMPTY_TEXT)).toBeOnTheScreen();
  });

  it("discards the whole workout", async () => {
    await renderScreen();
    await addFromLibrary("Bench Press");

    await user.press(screen.getByRole("button", { name: "Discard workout" }));
    await user.press(await screen.findByText("Discard Workout"));

    expect(await screen.findByText(EMPTY_TEXT)).toBeOnTheScreen();
    await waitFor(async () => expect(await AsyncStorage.getItem(`activeWorkout_${USER.id}`)).toBeNull());
  });
});

describe("saving a workout", () => {
  it("blocks saving and points out empty fields", async () => {
    const backend = await renderScreen();
    await addFromLibrary("Bench Press");

    await user.press(screen.getByText("Save Workout"));

    expect(screen.getByText("Please fill out both weight and reps for all sets.")).toBeOnTheScreen();
    expect(alertSpy).not.toHaveBeenCalledWith("Save Workout?", undefined, expect.any(Array));
    expect(backend.callsTo("POST", "/api/exercises/saveWorkout")).toHaveLength(0);
  });

  it("sends the filled-in workout with notes after confirming, then resets", async () => {
    const backend = await renderScreen();
    await addFromLibrary("Bench Press");

    await user.type(weightInputs()[0], "82,5");
    await user.type(repsInputs()[0], "5");
    await user.type(weightInputs()[1], "85");
    await user.type(repsInputs()[1], "3");
    await user.press(screen.getByRole("button", { name: "Notes for Bench Press" }));
    await user.type(screen.getByPlaceholderText("Type your notes for Bench Press here..."), "Paused reps");

    await user.press(screen.getByText("Save Workout"));
    await pressAlertButton(alertSpy, "Save Workout?", "Save");

    expect(backend.callsTo("POST", "/api/exercises/saveWorkout")[0].body).toEqual({
      name: "My Workout",
      exercises: [{ exerciseId: 7, notes: "Paused reps", sets: [{ kg: 82.5, reps: 5 }, { kg: 85, reps: 3 }] }],
    });
    expect(await screen.findByText(EMPTY_TEXT)).toBeOnTheScreen();
  });

  it("keeps the workout and shows an error when the server fails", async () => {
    await renderScreen({ "POST /api/exercises/saveWorkout": () => ({ status: 500, body: "db down" }) });
    await addFromLibrary("Squat");

    await user.type(weightInputs()[0], "100");
    await user.type(repsInputs()[0], "5");
    await user.press(screen.getByText("Save Workout"));
    await pressAlertButton(alertSpy, "Save Workout?", "Save");

    expect(alertSpy).toHaveBeenCalledWith("Error", "Failed to save workout. Please try again.");
    expect(screen.getByText("Squat")).toBeOnTheScreen();
  });
});

describe("programs", () => {
  it("loads every exercise of a program", async () => {
    await renderScreen();

    await user.press(screen.getByText("Program"));
    await user.press(await screen.findByText("Push Day"));

    expect(await screen.findByText("Bench Press")).toBeOnTheScreen();
    expect(await screen.findByText("Squat")).toBeOnTheScreen();
  });

  it("saves the current exercises as a program", async () => {
    const backend = await renderScreen();
    await addFromLibrary("Bench Press");

    await user.press(screen.getByText("Save as Program"));
    await user.type(await screen.findByPlaceholderText("Program Name (e.g., Push Day)"), "Chest Day");
    await user.press(screen.getAllByText("Save Program").at(-1)!);

    expect(await screen.findByText("Program saved!")).toBeOnTheScreen();
    expect(backend.callsTo("POST", "/api/exercises/saveProgram")[0].body).toEqual({ name: "Chest Day", exerciseIds: [7] });
  });
});
