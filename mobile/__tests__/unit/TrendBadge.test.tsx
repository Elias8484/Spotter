import { render, screen } from "@testing-library/react-native";
import TrendBadge, { estimatedOneRepMax } from "../../components/workout/TrendBadge";
import { WorkoutSet } from "../../types/workout";

const set = (overrides: Partial<WorkoutSet>): WorkoutSet => ({ id: "s1", weight: "", reps: "", ...overrides });

describe("estimatedOneRepMax", () => {
  it("returns the weight itself for a single rep", () => {
    expect(estimatedOneRepMax(100, 1)).toBe(100);
  });

  it("uses the Epley formula for more than one rep", () => {
    expect(estimatedOneRepMax(100, 10)).toBeCloseTo(133.33, 2);
  });
});

describe("TrendBadge", () => {
  it("shows nothing when there is no previous set", async () => {
    await render(<TrendBadge set={set({ weight: "100", reps: "5" })} />);
    expect(screen.queryByText(/%/)).not.toBeOnTheScreen();
    expect(screen.queryByText("—")).not.toBeOnTheScreen();
  });

  it("shows nothing until both weight and reps are filled in", async () => {
    await render(<TrendBadge set={set({ weight: "100", reps: "", lastKg: 100, lastReps: 5 })} />);
    expect(screen.queryByText(/%/)).not.toBeOnTheScreen();
  });

  it("shows an up arrow and the % gain when the set beats last time", async () => {
    // 110x5 vs 100x5 = +10%
    await render(<TrendBadge set={set({ weight: "110", reps: "5", lastKg: 100, lastReps: 5 })} />);
    expect(screen.getByText("↑10.0%")).toBeOnTheScreen();
  });

  it("shows a down arrow and the % drop when the set is weaker than last time", async () => {
    await render(<TrendBadge set={set({ weight: "90", reps: "5", lastKg: 100, lastReps: 5 })} />);
    expect(screen.getByText("↓10.0%")).toBeOnTheScreen();
  });

  it("shows a dash when the set equals last time", async () => {
    await render(<TrendBadge set={set({ weight: "100", reps: "5", lastKg: 100, lastReps: 5 })} />);
    expect(screen.getByText("—")).toBeOnTheScreen();
  });

  it("accepts a comma as decimal separator", async () => {
    // 102,5 vs 100 kg = +2.5%
    await render(<TrendBadge set={set({ weight: "102,5", reps: "5", lastKg: 100, lastReps: 5 })} />);
    expect(screen.getByText("↑2.5%")).toBeOnTheScreen();
  });
});
