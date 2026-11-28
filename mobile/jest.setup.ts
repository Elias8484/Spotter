// Runs before every test file. Replaces native libraries with fakes.
import "react-native-gesture-handler/jestSetup";

jest.mock("@react-native-async-storage/async-storage", () =>
  require("@react-native-async-storage/async-storage/jest/async-storage-mock")
);

jest.mock("react-native-safe-area-context", () => require("react-native-safe-area-context/jest/mock").default);

jest.mock("react-native-gesture-handler", () => ({
  ...jest.requireActual("react-native-gesture-handler"),
  GestureDetector: ({ children }: { children: React.ReactNode }) => children,
}));

jest.mock("react-native-reanimated", () => {
  const { View, ScrollView } = require("react-native");
  const Animated = { View, ScrollView, createAnimatedComponent: (c: unknown) => c };
  return {
    __esModule: true,
    default: Animated,
    ...Animated,
    useSharedValue: (value: unknown) => ({ value }),
    useAnimatedStyle: (style: () => object) => style(),
    useAnimatedRef: () => ({ current: null }),
    useScrollOffset: () => ({ value: 0 }),
    interpolate: (_value: number, _input: number[], output: number[]) => output[0],
    withTiming: (to: unknown) => to,
    withDelay: (_ms: number, to: unknown) => to,
    withSequence: (...steps: unknown[]) => steps[steps.length - 1],
  };
});
