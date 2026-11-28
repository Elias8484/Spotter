// Shows how a set compares with the same set last time, as a % change in estimated 1-rep max (Epley formula).
// Renders an empty spacer until there is both a previous set and a filled-in current set, so the row layout stays put.
import { Text, View } from "react-native";
import { WorkoutSet } from "../../types/workout";

export const estimatedOneRepMax = (kg: number, reps: number) => (reps === 1 ? kg : kg * (1 + reps / 30));

export default function TrendBadge({ set }: { set: WorkoutSet }) {
  if (set.lastKg === undefined || set.lastReps === undefined) return <View style={{ flex: 0.5 }} />;

  const currentKg = parseFloat(set.weight.replace(",", ".")) || 0;
  const currentReps = parseInt(set.reps) || 0;
  if (currentKg === 0 || currentReps === 0) return <View style={{ flex: 0.5 }} />;

  const current = estimatedOneRepMax(currentKg, currentReps);
  const last = estimatedOneRepMax(set.lastKg, set.lastReps);

  const diff = ((current - last) / last) * 100;
  const trend = diff > 0 ? 1 : diff < 0 ? -1 : 0;
  if (trend === 0) return <Text style={{ flex: 0.5, textAlign: "center", color: "#6e6e73", fontSize: 12 }}>—</Text>;

  const color = trend === 1 ? "#4CAF50" : "#e53935";
  const arrow = trend === 1 ? "↑" : "↓";
  return (
    <Text style={{ flex: 0.5, textAlign: "center", color, fontSize: 11, fontWeight: "700" }}>
      {arrow}{Math.abs(diff).toFixed(1)}%
    </Text>
  );
}
