// The workout currently being logged: its exercise cards, their sets, and saving it to the server.
// The workout is also kept in AsyncStorage per user, so it survives the app closing.
// If the stored workout is more than 12 hours old, the user is asked whether to continue it.
import { useEffect, useRef, useState } from "react";
import { Alert } from "react-native";
import AsyncStorage from "@react-native-async-storage/async-storage";
import { useAuth } from "../context/auth";
import { API_BASE } from "../constants/api";
import { Exercise, LibraryExercise, WorkoutSet } from "../types/workout";

const STALE_AFTER_HOURS = 12;

export const libraryIdOf = (exercise: Exercise) => parseInt(exercise.id.split("-")[0]);

const parseKg = (weight: string) => parseFloat(weight.replace(",", ".")) || 0;
const parseReps = (reps: string) => parseInt(reps) || 0;

export function useActiveWorkout() {
  const { token, user } = useAuth();
  const sessionKey = `activeWorkout_${user?.id}`;

  const [exercises, setExercises] = useState<Exercise[]>([]);
  const [hasRestored, setHasRestored] = useState(false);

  const exercisesRef = useRef(exercises);
  exercisesRef.current = exercises;

  // Restore the stored workout once the user is known.
  // hasRestored only turns true once that's settled; for an old workout that means after the user answers.
  useEffect(() => {
    if (!user) return;
    const restore = async () => {
      let stored: { exercises: Exercise[]; savedAt: number } | null = null;
      try {
        const saved = await AsyncStorage.getItem(sessionKey);
        if (saved) stored = JSON.parse(saved);
      } catch (err) {
        console.error("Failed to load session", err);
      }

      if (!stored) {
        setHasRestored(true);
        return;
      }

      const hoursPassed = (Date.now() - stored.savedAt) / (1000 * 60 * 60);
      if (hoursPassed <= STALE_AFTER_HOURS) {
        setExercises(stored.exercises);
        setHasRestored(true);
        return;
      }

      const old = stored.exercises;
      Alert.alert(
        "Continue Workout?",
        "You have an unfinished workout from earlier. Continue or start a new workout?",
        [
          { text: "Start New", onPress: () => setHasRestored(true) },
          { text: "Continue", onPress: () => { setExercises(old); setHasRestored(true); } },
        ]
      );
    };
    restore();
  }, [sessionKey]);

  // Store every change. Waits for the restore so the empty starting list can't wipe the stored workout.
  useEffect(() => {
    if (!user || !hasRestored) return;
    if (exercises.length > 0) {
      AsyncStorage.setItem(sessionKey, JSON.stringify({ exercises, savedAt: Date.now() }));
    } else {
      AsyncStorage.removeItem(sessionKey);
    }
  }, [exercises, hasRestored, sessionKey]);

  // Adds a card at the front. Used for a freshly created exercise, which has no history yet.
  const addExercise = (exercise: Exercise) => {
    setExercises(prev => [exercise, ...prev]);
  };

  // Adds a library exercise, prefilled with as many sets as last time (last kg/reps shown as placeholders).
  // Returns false without adding if it's already in the workout, unless skipDuplicateCheck is set.
  const addFromLibrary = async (ex: LibraryExercise, skipDuplicateCheck = false): Promise<boolean> => {
    if (!skipDuplicateCheck && exercisesRef.current.some(e => e.name === ex.name)) return false;

    let sets: WorkoutSet[] = [{ id: Date.now() + "-set-0", weight: "", reps: "" }];
    let lastSets: { kg: number; reps: number }[] | undefined;

    try {
      const res = await fetch(`${API_BASE}/api/exercises/getLastExerciseData/${ex.id}`, {
        headers: { "Authorization": `Bearer ${token}` },
      });
      if (res.ok) {
        const data = await res.json();
        if (data.sets?.length > 0) {
          sets = data.sets.map((s: any, i: number) => ({
            id: `${Date.now()}-set-${i}`,
            weight: "",
            reps: "",
            lastKg: s.kg,
            lastReps: s.reps,
          }));
          lastSets = data.sets.map((s: any) => ({ kg: s.kg, reps: s.reps }));
        }
      }
    } catch (err) {
      console.error("Failed to fetch individual exercise set data", err);
    }

    addExercise({
      id: `${ex.id}-${Date.now()}`,
      name: ex.name,
      muscleGroup: ex.muscleGroup,
      notes: ex.notes,
      sets,
      lastSets,
    });
    return true;
  };

  const removeExercise = (exerciseId: string) => {
    setExercises(prev => prev.filter(ex => ex.id !== exerciseId));
  };

  // Changes one exercise card and leaves the rest untouched.
  const updateExercise = (exerciseId: string, change: (ex: Exercise) => Exercise) => {
    setExercises(prev => prev.map(ex => (ex.id === exerciseId ? change(ex) : ex)));
  };

  const addSet = (exerciseId: string) => {
    updateExercise(exerciseId, ex => {
      const last = ex.lastSets?.[ex.sets.length];
      return {
        ...ex,
        sets: [...ex.sets, {
          id: Date.now().toString(),
          weight: "",
          reps: "",
          lastKg: last?.kg,
          lastReps: last?.reps,
        }],
      };
    });
  };

  const updateSet = (exerciseId: string, setId: string, field: "weight" | "reps", value: string) => {
    updateExercise(exerciseId, ex => ({
      ...ex,
      sets: ex.sets.map(s => (s.id === setId ? { ...s, [field]: value } : s)),
    }));
  };

  const removeSet = (exerciseId: string, setId: string) => {
    updateExercise(exerciseId, ex => ({
      ...ex,
      sets: ex.sets
        .filter(s => s.id !== setId)
        .map((s, i) => ({ ...s, lastKg: ex.lastSets?.[i]?.kg, lastReps: ex.lastSets?.[i]?.reps })),
    }));
  };

  const updateNotes = (exerciseId: string, notes: string) => {
    updateExercise(exerciseId, ex => ({ ...ex, notes }));
  };

  const clear = () => setExercises([]);

  // Sends the workout to the server and clears it on success.
  const saveWorkout = async (): Promise<boolean> => {
    try {
      const res = await fetch(`${API_BASE}/api/exercises/saveWorkout`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Authorization": `Bearer ${token}`,
        },
        body: JSON.stringify({
          name: "My Workout",
          exercises: exercisesRef.current.map(ex => ({
            exerciseId: libraryIdOf(ex),
            notes: ex.notes,
            sets: ex.sets.map(s => ({ kg: parseKg(s.weight), reps: parseReps(s.reps) })),
          })),
        }),
      });
      if (!res.ok) {
        console.error("Save workout failed", await res.text());
        return false;
      }
      await AsyncStorage.removeItem(sessionKey);
      clear();
      return true;
    } catch (err) {
      console.error("Failed to save workout", err);
      return false;
    }
  };

  return {
    exercises,
    addExercise,
    addFromLibrary,
    removeExercise,
    addSet,
    updateSet,
    removeSet,
    updateNotes,
    clear,
    saveWorkout,
  };
}
