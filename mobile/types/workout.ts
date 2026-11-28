// Shared workout types used by screens, hooks and modals.

// lastKg/lastReps are what the user lifted for this set last time, used as placeholders and for TrendBadge.
export type WorkoutSet = {
  id: string;
  weight: string;
  reps: string;
  lastKg?: number;
  lastReps?: number;
};

// An exercise card in the active workout.
export type Exercise = {
  id: string;
  name: string;
  muscleGroup: string;
  notes: string;
  sets: WorkoutSet[];
  lastSets?: { kg: number; reps: number }[];
};

// ---- The users saved exercises and programs ----

export type LibraryExercise = { id: string; name: string; muscleGroup: string; notes: string };

export type Program = { id: string; name: string; exercises: string[] };

// ---- Past workouts ----

// Summary shape used in the history list.
export type WorkoutHistory = {
  id: number;
  createdAt: string;
  totalKg: number;
  muscleGroups: { muscleGroup: string; sets: number }[];
};

// Full shape of one past workout, used on the detail page.
export type WorkoutDetailSet = { kg: number; reps: number };
export type WorkoutDetailExercise = { name: string; muscleGroup: string; sets: WorkoutDetailSet[] };
export type WorkoutDetail = {
  id: number;
  createdAt: string;
  totalKg: number;
  exercises: WorkoutDetailExercise[];
};
