// The user's saved programs
import { useCallback, useEffect, useState } from "react";
import { useAuth } from "../context/auth";
import { API_BASE } from "../constants/api";
import { Program } from "../types/workout";

export function usePrograms() {
  const { token } = useAuth();
  const [programs, setPrograms] = useState<Program[]>([]);

  const refresh = useCallback(async () => {
    if (!token) return;
    try {
      const res = await fetch(`${API_BASE}/api/exercises/getPrograms`, {
        headers: { "Authorization": `Bearer ${token}` },
      });
      if (res.ok) setPrograms(await res.json());
    } catch (err) {
      console.error("Failed to fetch programs", err);
    }
  }, [token]);

  useEffect(() => { refresh(); }, [refresh]);

  const saveProgram = async (name: string, exerciseIds: number[]): Promise<boolean> => {
    try {
      const res = await fetch(`${API_BASE}/api/exercises/saveProgram`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Authorization": `Bearer ${token}`,
        },
        body: JSON.stringify({ name, exerciseIds }),
      });
      if (!res.ok) return false;
      await refresh();
      return true;
    } catch (err) {
      console.error("Failed to save exercise program", err);
      return false;
    }
  };

  const deleteProgram = async (programId: string) => {
    try {
      const res = await fetch(`${API_BASE}/api/exercises/deleteProgram/${programId}`, {
        method: "DELETE",
        headers: { "Authorization": `Bearer ${token}` },
      });
      if (res.ok) await refresh();
    } catch (err) {
      console.error("Failed to delete program", err);
    }
  };

  return { programs, refresh, saveProgram, deleteProgram };
}
