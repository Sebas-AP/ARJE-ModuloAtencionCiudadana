export function shouldAutoRecenter(hasCenteredOnce: boolean, isPlaceholderCenter: boolean): boolean {
  return !hasCenteredOnce && !isPlaceholderCenter;
}
