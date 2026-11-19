import React from 'react';
import { Modal, View, Text, TouchableOpacity, StyleSheet } from 'react-native';
import { APP_THEME } from '../theme/appTheme';

interface ConfirmModalProps {
  visible: boolean;
  title: string;
  message: string;
  confirmLabel?: string;
  cancelLabel?: string;
  onConfirm: () => void;
  onCancel?: () => void;
}

/** Branded modal matching PanelAdmin's modal design, used instead of the native Alert API so it never inherits the device's dark system theme. */
export const ConfirmModal: React.FC<ConfirmModalProps> = ({
  visible,
  title,
  message,
  confirmLabel = 'Confirmar',
  cancelLabel,
  onConfirm,
  onCancel,
}) => (
  <Modal visible={visible} transparent animationType="fade" onRequestClose={onCancel}>
    <View style={styles.overlay}>
      <View style={styles.card}>
        <View style={styles.header}>
          <Text style={styles.headerText}>{title}</Text>
        </View>
        <View style={styles.body}>
          <Text style={styles.message}>{message}</Text>
          <View style={styles.actions}>
            {cancelLabel && onCancel && (
              <TouchableOpacity accessibilityRole="button" style={styles.cancelButton} onPress={onCancel}>
                <Text style={styles.cancelText}>{cancelLabel}</Text>
              </TouchableOpacity>
            )}
            <TouchableOpacity
              accessibilityRole="button"
              style={[styles.confirmButton, !cancelLabel && styles.confirmButtonFull]}
              onPress={onConfirm}
            >
              <Text style={styles.confirmText}>{confirmLabel}</Text>
            </TouchableOpacity>
          </View>
        </View>
      </View>
    </View>
  </Modal>
);

const styles = StyleSheet.create({
  overlay: { flex: 1, backgroundColor: 'rgba(15,23,42,0.65)', alignItems: 'center', justifyContent: 'center', padding: 20 },
  card: { width: '100%', maxWidth: 380, backgroundColor: '#FFFFFF', borderRadius: 16, overflow: 'hidden' },
  header: { backgroundColor: APP_THEME.colors.royal, paddingVertical: 16, paddingHorizontal: 20 },
  headerText: { color: '#FFFFFF', fontFamily: 'InriaSans_700Bold', fontSize: 17 },
  body: { padding: 20, gap: 18 },
  message: { color: APP_THEME.colors.ink, fontFamily: 'InriaSans_400Regular', fontSize: 15, lineHeight: 21 },
  actions: { flexDirection: 'row', justifyContent: 'flex-end', gap: 10 },
  cancelButton: { paddingVertical: 10, paddingHorizontal: 16, borderRadius: 10, borderWidth: 1, borderColor: '#CBD5E1', backgroundColor: '#FFFFFF' },
  cancelText: { color: '#475569', fontFamily: 'InriaSans_700Bold', fontSize: 14 },
  confirmButton: { paddingVertical: 10, paddingHorizontal: 18, borderRadius: 10, backgroundColor: APP_THEME.colors.primary },
  confirmButtonFull: { flex: 1, alignItems: 'center' },
  confirmText: { color: '#FFFFFF', fontFamily: 'InriaSans_700Bold', fontSize: 14 },
});
