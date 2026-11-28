// The user's saved exercises that they can build workout from.
import { useCallback, useEffect, useState } from "react";
import { useAuth } from "../context/auth";
import { API_BASE } from "../constants/api";
import { LibraryExercise } from "../types/workout";

export function useExerciseLibrary() {
  const { token } = useAuth();
  const [exercises, setExercises] = useState<LibraryExercise[]>([]);

  const refresh = useCallback(async () => {
    if (!token) return;
    try {
      const res = await fetch(`${API_BASE}/api/exercises/getExercises`, {
        headers: { "Authorization": `Bearer ${token}` },
      });
      setExercises(await res.json());
    } catch (err) {
      console.error("Failed to fetch exercises", err);
    }
  }, [token]);

  useEffect(() => { refresh(); }, [refresh]);

  const createExercise = async (name: string, muscleGroup: string): Promise<LibraryExercise> => {
    const res = await fetch(`${API_BASE}/api/exercises/createNewExercise`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "Authorization": `Bearer ${token}`,
      },
      body: JSON.stringify({ name, muscleGroup: muscleGroup || "None" }),
    });
    const text = await res.text();
    if (!res.ok) throw new Error(text || "Failed to create exercise");
    const data = JSON.parse(text);
    await refresh();
    return { id: data.id.toString(), name: data.name, muscleGroup: data.muscleGroup, notes: "" };
  };

  const deleteExercise = async (id: string) => {
    try {
      const res = await fetch(`${API_BASE}/api/exercises/deleteExercise/${id}`, {
        method: "DELETE",
        headers: { "Authorization": `Bearer ${token}` },
      });
      if (res.ok) await refresh();
    } catch (err) {
      console.error("Failed to delete exercise", err);
    }
  };

  return { exercises, refresh, createExercise, deleteExercise };
}
