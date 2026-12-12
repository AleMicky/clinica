import * as React from "react";

/**
 * Estado local que se reinicia a `derive(source)` cada vez que `source` cambia.
 * Sustituye al patrón `useEffect(() => setState(...), [source])`, ajustando el
 * estado durante el render (https://react.dev/learn/you-might-not-need-an-effect).
 */
export function useDerivedState<T, S>(
  source: T,
  derive: (source: T) => S,
): [S, React.Dispatch<React.SetStateAction<S>>] {
  const [state, setState] = React.useState<S>(() => derive(source));
  const [prevSource, setPrevSource] = React.useState<T>(source);

  if (!Object.is(prevSource, source)) {
    setPrevSource(source);
    setState(derive(source));
  }

  return [state, setState];
}
