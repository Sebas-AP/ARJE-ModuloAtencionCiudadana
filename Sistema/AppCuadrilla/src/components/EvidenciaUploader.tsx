import React, { useState } from 'react';
import { View, Text, StyleSheet, TouchableOpacity, Image, ActivityIndicator, Platform, Modal, TextInput, useWindowDimensions } from 'react-native';
import { Ionicons } from '@expo/vector-icons';
import { LinearGradient } from 'expo-linear-gradient';
import * as ImagePicker from 'expo-image-picker';
import { ExpoSpeechRecognitionModule, useSpeechRecognitionEvent } from 'expo-speech-recognition';
import { showAlert } from '../utils/alert';
import { reportesService } from '../services/reportesService';
import { getOperationFeedback, operationFeedbackMessages } from '../services/fieldUiPolicy';
import type { SyncResult } from '../services/syncService';
import { fitArtboard } from '../theme/figmaArtboard';

interface EvidenciaUploaderProps {
  idReporte: number;
  onSuccess?: (result: SyncResult) => void;
  disabled?: boolean;
}

export const EvidenciaUploader: React.FC<EvidenciaUploaderProps> = ({
  idReporte,
  onSuccess,
  disabled = false,
}) => {
  const [imagen, setImagen] = useState<string | null>(null);
  const [archivo, setArchivo] = useState<{ name: string; mimeType: string } | null>(null);
  const [subiendo, setSubiendo] = useState(false);
  const [showAudioModal, setShowAudioModal] = useState(false);
  const [grabando, setGrabando] = useState(false);
  const [transcripcion, setTranscripcion] = useState('');
  const { width, height } = useWindowDimensions();
  const modalScale = fitArtboard(width, height);

  useSpeechRecognitionEvent('result', (event) => {
    const texto = event.results[0]?.transcript;
    if (texto) setTranscripcion(texto);
  });
  useSpeechRecognitionEvent('end', () => setGrabando(false));
  useSpeechRecognitionEvent('error', (event) => {
    setGrabando(false);
    if (event.error !== 'no-speech') {
      showAlert('Error de reconocimiento de voz', event.message || 'No se pudo transcribir el audio.');
    }
  });

  const abrirGrabadora = () => {
    setTranscripcion('');
    setShowAudioModal(true);
  };

  const alternarGrabacion = async () => {
    if (grabando) {
      ExpoSpeechRecognitionModule.stop();
      return;
    }
    const permiso = await ExpoSpeechRecognitionModule.requestPermissionsAsync();
    if (!permiso.granted) {
      showAlert('Permiso denegado', 'Se necesita acceso al micrófono y al reconocimiento de voz para grabar notas de audio');
      return;
    }
    setGrabando(true);
    ExpoSpeechRecognitionModule.start({ lang: 'es-MX', interimResults: true, continuous: false });
  };

  const guardarTranscripcion = async () => {
    const texto = transcripcion.trim();
    if (!texto || subiendo || disabled) return;

    setSubiendo(true);
    try {
      const result = await reportesService.subirEvidenciaAudio(idReporte, texto);
      showAlert('Evidencia', operationFeedbackMessages[getOperationFeedback(result)]);
      setShowAudioModal(false);
      setTranscripcion('');
      onSuccess?.(result);
    } catch (error: unknown) {
      console.error('Error subiendo transcripción de audio:', error);
      showAlert('Error', error instanceof Error ? error.message : 'No se pudo guardar la nota de audio');
    } finally {
      setSubiendo(false);
    }
  };

  const cerrarGrabadora = () => {
    if (grabando) ExpoSpeechRecognitionModule.abort();
    setGrabando(false);
    setShowAudioModal(false);
  };

  const aplicarSeleccion = (asset: ImagePicker.ImagePickerAsset) => {
    const extension = (asset.mimeType?.split('/')[1] ?? asset.fileName?.split('.').pop() ?? 'jpg').toLowerCase();
    const name = asset.fileName ?? `evidencia_${idReporte}_${Date.now()}.${extension}`;
    const mimeType = asset.mimeType ?? `image/${extension === 'jpg' ? 'jpeg' : extension}`;
    setImagen(asset.uri);
    setArchivo({ name, mimeType });
  };

  const seleccionarImagen = async () => {
    if (disabled) return;

    const { status } = await ImagePicker.requestMediaLibraryPermissionsAsync();
    if (status !== 'granted') {
      showAlert('Permiso denegado', 'Se necesita acceso a la galería para seleccionar imágenes');
      return;
    }

    const result = await ImagePicker.launchImageLibraryAsync({
      mediaTypes: ImagePicker.MediaTypeOptions.Images,
      allowsEditing: true,
      aspect: [4, 3],
      quality: 0.8,
    });

    if (!result.canceled && result.assets[0]) {
      aplicarSeleccion(result.assets[0]);
    }
  };

  const tomarFoto = async () => {
    if (disabled) return;

    const { status } = await ImagePicker.requestCameraPermissionsAsync();
    if (status !== 'granted') {
      showAlert('Permiso denegado', 'Se necesita acceso a la cámara para tomar fotos');
      return;
    }

    const result = await ImagePicker.launchCameraAsync({
      allowsEditing: true,
      aspect: [4, 3],
      quality: 0.8,
    });

    if (!result.canceled && result.assets[0]) {
      aplicarSeleccion(result.assets[0]);
    }
  };

  const subirEvidencia = async () => {
    if (!imagen || !archivo || subiendo || disabled) return;

    setSubiendo(true);
    try {
      const result = await reportesService.subirEvidenciaResolucion(idReporte, imagen, archivo.name, archivo.mimeType);

      showAlert('Evidencia', operationFeedbackMessages[getOperationFeedback(result)]);
      setImagen(null);
      setArchivo(null);
      onSuccess?.(result);
    } catch (error: unknown) {
      console.error('Error subiendo evidencia:', error);
      showAlert('Error', error instanceof Error ? error.message : 'No se pudo guardar la evidencia');
    } finally {
      setSubiendo(false);
    }
  };

  const eliminarImagen = () => {
    setImagen(null);
    setArchivo(null);
  };

  const agregarEvidencia = () => {
    if (Platform.OS === 'web') {
      void seleccionarImagen();
      return;
    }
    showAlert('Agregar evidencia', 'Elige cómo agregar la foto del reporte.', [
      { text: 'Cancelar', style: 'cancel' },
      { text: 'Tomar foto', onPress: () => { void tomarFoto(); } },
      { text: 'Galería', onPress: () => { void seleccionarImagen(); } },
    ]);
  };

  return (
    <View style={styles.container}>
      {!imagen ? (
        <View style={styles.buttonRow}>
          <TouchableOpacity accessibilityRole="button" style={styles.actionButton} onPress={abrirGrabadora} disabled={disabled || subiendo}>
            <View style={styles.actionIcon}><Ionicons name="mic-outline" size={20} color="#FFF" /></View><Text style={styles.buttonText}>Grabar audio</Text>
          </TouchableOpacity>
          <TouchableOpacity accessibilityRole="button" style={styles.actionButton} onPress={agregarEvidencia} disabled={disabled || subiendo}>
            <View style={styles.actionIcon}><Ionicons name="camera-outline" size={24} color="#FFF" /></View><Text style={styles.buttonText}>Agregar</Text>
          </TouchableOpacity>
        </View>
      ) : (
        <View style={styles.previewContainer}>
          <Image source={{ uri: imagen }} style={styles.previewImage} />
          <View style={styles.previewActions}>
            <TouchableOpacity style={styles.deleteButton} onPress={eliminarImagen} disabled={subiendo}>
              <Text style={styles.deleteText}>Eliminar</Text>
            </TouchableOpacity>
            <TouchableOpacity
              style={[styles.uploadButton, subiendo && styles.uploadButtonLoading]}
              onPress={subirEvidencia}
              disabled={disabled || subiendo}
            >
              {subiendo ? (
                <>
                  <ActivityIndicator size="small" color="#FFFFFF" />
                  <Text style={styles.uploadText}>Subiendo...</Text>
                </>
              ) : (
                <Text style={styles.uploadText}>Subir evidencia</Text>
              )}
            </TouchableOpacity>
          </View>
        </View>
      )}

      {imagen ? <Text style={styles.hint}>La evidencia se guardará en el dispositivo y se enviará al servidor cuando se pueda sincronizar.</Text> : null}
      <Modal visible={showAudioModal} transparent animationType="fade" statusBarTranslucent onRequestClose={cerrarGrabadora}>
        <View style={styles.modalBackdrop}>
          <View style={[styles.audioCard, { transform: [{ scale: modalScale }] }]} accessibilityViewIsModal>
            <View style={styles.audioHeader}>
              <View style={styles.audioHeaderTitle}><View style={[styles.audioDot, grabando && styles.audioDotActive]} /><Text style={styles.audioTitle}>Nota de audio</Text></View>
            </View>
            <LinearGradient colors={['#2200FF', '#0184FF']} start={{ x: 0, y: 0.5 }} end={{ x: 1, y: 0.5 }} style={styles.audioHero}>
              <TouchableOpacity accessibilityRole="button" style={styles.audioIconCircle} onPress={() => { void alternarGrabacion(); }}>
                <Ionicons name={grabando ? 'stop' : 'mic-outline'} size={28} color="#FFF" />
              </TouchableOpacity>
              <View style={styles.audioHeroCopy}>
                <Text style={styles.audioHeroTitle}>{grabando ? 'Grabando...' : 'Toca para grabar'}</Text>
                <Text style={styles.audioHeroText}>Habla con claridad; el texto transcrito aparecerá abajo y podrás corregirlo antes de guardar.</Text>
              </View>
            </LinearGradient>
            <TextInput
              style={styles.audioTranscriptInput}
              value={transcripcion}
              onChangeText={setTranscripcion}
              placeholder="La transcripción aparecerá aquí..."
              placeholderTextColor="#94A3B8"
              multiline
              editable={!grabando}
            />
            <View style={styles.audioActions}>
              <TouchableOpacity accessibilityRole="button" style={styles.audioCancel} onPress={cerrarGrabadora} disabled={subiendo}>
                <Text style={styles.audioCancelText}>Cancelar</Text>
              </TouchableOpacity>
              <TouchableOpacity
                accessibilityRole="button"
                style={[styles.audioSave, (!transcripcion.trim() || subiendo) && styles.audioSaveDisabled]}
                onPress={guardarTranscripcion}
                disabled={!transcripcion.trim() || subiendo}
              >
                {subiendo ? <ActivityIndicator size="small" color="#FFF" /> : <Text style={styles.audioSaveText}>Guardar</Text>}
              </TouchableOpacity>
            </View>
          </View>
        </View>
      </Modal>
    </View>
  );
};

const styles = StyleSheet.create({
  container: { width: 353 },
  buttonRow: {
    flexDirection: 'row',
    gap: 57,
  },
  actionButton: {
    width: 148,
    height: 54,
    padding: 0,
    paddingLeft: 12,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'flex-start',
    gap: 10,
    borderRadius: 20,
    borderWidth: 2,
    borderColor: '#0184FF',
    backgroundColor: '#F8FBFF',
  },
  actionIcon: { width: 44, height: 44, borderRadius: 14, backgroundColor: '#0184FF', alignItems: 'center', justifyContent: 'center' },
  buttonText: {
    fontFamily: 'InriaSans_700Bold',
    fontSize: 14,
    color: '#015FEB',
  },
  previewContainer: {
    marginBottom: 12,
  },
  previewImage: {
    width: '100%',
    height: 200,
    borderRadius: 8,
    marginBottom: 10,
  },
  previewActions: {
    flexDirection: 'row',
    gap: 10,
  },
  deleteButton: {
    flex: 1,
    paddingVertical: 12,
    borderRadius: 8,
    borderWidth: 1,
    borderColor: '#EF4444',
    backgroundColor: '#FFFFFF',
    alignItems: 'center',
  },
  deleteText: {
    fontSize: 14,
    fontWeight: '600',
    color: '#EF4444',
  },
  uploadButton: {
    flex: 1,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: 8,
    paddingVertical: 12,
    borderRadius: 8,
    backgroundColor: '#F36B2E',
  },
  uploadButtonLoading: {
    backgroundColor: '#EA580C',
  },
  uploadText: {
    fontSize: 14,
    fontWeight: '700',
    color: '#FFFFFF',
  },
  hint: {
    fontSize: 11,
    color: '#9A3412',
    fontStyle: 'italic',
    marginTop: 8,
  },
  modalBackdrop: { flex: 1, backgroundColor: 'rgba(0,0,0,0.35)', alignItems: 'center', justifyContent: 'center' },
  audioCard: { width: 332, padding: 24, gap: 18, borderWidth: 1, borderColor: '#E7F3FF', borderRadius: 28, backgroundColor: '#FFF', shadowColor: '#000', shadowOffset: { width: 0, height: 12 }, shadowOpacity: 0.08, shadowRadius: 20, elevation: 12 },
  audioHeader: { width: 284, height: 26, flexDirection: 'row', justifyContent: 'flex-start', alignItems: 'center' },
  audioHeaderTitle: { flexDirection: 'row', alignItems: 'center', gap: 8 },
  audioDot: { width: 10, height: 10, borderRadius: 5, backgroundColor: '#94A3B8' },
  audioDotActive: { backgroundColor: '#EF4444' },
  audioTitle: { color: '#015FEB', fontFamily: 'InriaSans_700Bold', fontSize: 13 },
  audioHero: { width: 284, height: 180, borderRadius: 24, padding: 24, alignItems: 'center', justifyContent: 'center', gap: 16 },
  audioIconCircle: { width: 72, height: 72, borderRadius: 36, borderWidth: 1, borderColor: 'rgba(255,255,255,0.2)', backgroundColor: 'rgba(255,255,255,0.08)', alignItems: 'center', justifyContent: 'center' },
  audioHeroCopy: { width: 236, alignItems: 'center', gap: 6 },
  audioHeroTitle: { color: '#FFF', fontFamily: 'InriaSans_700Bold', fontSize: 20, lineHeight: 26, textAlign: 'center' },
  audioHeroText: { color: 'rgba(255,255,255,0.8)', fontFamily: 'InriaSans_400Regular', fontSize: 13, lineHeight: 18, textAlign: 'center' },
  audioTranscriptInput: {
    width: 284,
    minHeight: 110,
    maxHeight: 140,
    borderRadius: 16,
    borderWidth: 1,
    borderColor: '#E2E8F0',
    backgroundColor: '#F8FAFC',
    padding: 12,
    fontSize: 14,
    color: '#1E293B',
    textAlignVertical: 'top',
  },
  audioActions: { width: 284, flexDirection: 'row', gap: 10 },
  audioCancel: { flex: 1, paddingVertical: 14, borderRadius: 16, borderWidth: 1, borderColor: '#CBD5E1', alignItems: 'center', justifyContent: 'center' },
  audioCancelText: { color: '#475569', fontFamily: 'InriaSans_700Bold', fontSize: 14 },
  audioSave: { flex: 1, paddingVertical: 14, borderRadius: 16, backgroundColor: '#0184FF', alignItems: 'center', justifyContent: 'center' },
  audioSaveDisabled: { backgroundColor: '#93C5FD' },
  audioSaveText: { color: '#FFF', fontFamily: 'InriaSans_700Bold', fontSize: 14 },
});
