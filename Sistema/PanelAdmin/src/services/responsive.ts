export const DEFAULT_MOBILE_BREAKPOINT = 880;

export function isMobileWidth(width: number, breakpoint: number = DEFAULT_MOBILE_BREAKPOINT): boolean {
  return width < breakpoint;
}
