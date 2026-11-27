import { Alert, Platform } from 'react-native';

// This project's tsconfig has no "dom" lib, so the web-only globals used
// below (only reachable after the Platform.OS === 'web' check) aren't typed.
declare const window: { alert(message?: string): void; confirm(message?: string): boolean };

export interface AlertButton {
  text: string;
  onPress?: () => void;
  style?: 'default' | 'cancel' | 'destructive';
}

/**
 * Cross-platform replacement for `Alert.alert`: `Alert.alert` is a no-op on
 * react-native-web, which silently swallowed errors, notices and confirmations.
 * shortcut: uses blocking window.alert/confirm on web (not styled, blocks the
 * tab); upgrade to a custom modal if that UX becomes a problem.
 */
export function showAlert(title: string, message?: string, buttons?: AlertButton[]): void {
  if (Platform.OS !== 'web') {
    Alert.alert(title, message, buttons);
    return;
  }

  const list = buttons && buttons.length > 0 ? buttons : [{ text: 'OK' }];
  const text = [title, message].filter(Boolean).join('\n\n');

  if (list.length === 1) {
    window.alert(text);
    list[0].onPress?.();
    return;
  }

  const cancelButton = list.find((button) => button.style === 'cancel');
  const confirmButton = list.find((button) => button !== cancelButton) ?? list[list.length - 1];
  if (window.confirm(text)) confirmButton.onPress?.();
  else cancelButton?.onPress?.();
}
