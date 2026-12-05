import React, { useState, useCallback, useEffect, useRef } from 'react';
import {
  StyleSheet,
  View,
  Text,
  TextInput,
  TouchableOpacity,
  ScrollView,
  SafeAreaView,
  StatusBar,
  ActivityIndicator,
  Modal,
  Image,
  KeyboardAvoidingView,
  Platform,
} from 'react-native';
import { useNavigation } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { RootStackParamList } from '../navigation/types';
import { showAlert } from '../utils/alert';
import { evidenciaAttachmentFromAsset } from '../services/evidenciaAssetModel';
import {
  COLORS, SPACING, FONT_SIZES, FONT_WEIGHTS, BORDER_RADIUS,
  PROBLEMAS_FRECUENTES, OTRO_PROBLEMA_LABEL, MIN_DESCRIPCION_OTRO_LENGTH, MAX_DESCRIPCION_LENGTH,
} from '../constants';
import { useLocation } from '../hooks/useLocation';
import { useOfflineQueue } from '../hooks/useOfflineQueue';
import { useProfile } from '../hooks/useProfile';
import { useSpeechRecognition } from '../hooks/useSpeechRecognition';
import { reportesService } from '../services/reportes';
import { Coordenadas, TipoEvidencia } from '../types';
import ReporteLocationMap from '../components/ReporteLocationMap';
import { Chip } from '../components/Chip';
import { getConfirmedReportLocation, applySuggestedCoordinate, selectCoordinate } from '../services/reportLocationModel';
import { MaterialCommunityIcons, Ionicons } from '@expo/vector-icons';
import * as ImagePicker from 'expo-image-picker';
import * as Sharing from 'expo-sharing';
import * as Clipboard from 'expo-clipboard';
import { captureRef } from 'react-native-view-shot';

type NavigationProp = NativeStackNavigationProp<RootStackParamList>;

interface EvidenciaLocal {
  uri: string;
  tipo: TipoEvidencia;
  name: string;
  mimeType: string;
  status: 'pending' | 'uploading' | 'synced' | 'failed';
  error?: string;
}

export const CrearReporteScreen = () => {
  const navigation = useNavigation<NavigationProp>();
  const speech = useSpeechRecognition();
  const {
    requestPermission,
    getCurrentLocation,
    error: locationError,
    isLoading: isLocating,
  } = useLocation();
  const { addToQueue } = useOfflineQueue();
  const { profile, updateField: updateProfileField } = useProfile();

  // Paso actual (1 o 2)
  const [paso, setPaso] = useState<1 | 2>(1);

  // Datos del Paso 1
  const [numeroContrato, setNumeroContrato] = useState('');
  const [nombre, setNombre] = useState('');
  const [telefono, setTelefono] = useState('');
  const [direccion, setDireccion] = useState('');
  const [paso1Error, setPaso1Error] = useState<string | null>(null);

  // Precargar los datos de contacto guardados en el Perfil
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- sincroniza desde el perfil cargado de forma asíncrona
    if (profile.numeroContrato) setNumeroContrato(profile.numeroContrato);
    if (profile.nombreCiudadano) setNombre(profile.nombreCiudadano);
    if (profile.telefonoCiudadano) setTelefono(profile.telefonoCiudadano);
  }, [profile]);

  // Datos del Paso 2
  const [problemaSeleccionado, setProblemaSeleccionado] = useState<string | null>(null);
  const [descripcion, setDescripcion] = useState('');
  const [selectedCoordinate, setSelectedCoordinate] = useState<Coordenadas | null>(null);
  const [locationConfirmed, setLocationConfirmed] = useState(false);
  const [evidencias, setEvidencias] = useState<EvidenciaLocal[]>([]);
  const [evidenceUploadComplete, setEvidenceUploadComplete] = useState(false);

  // Modales
  const [modalAudioVisible, setModalAudioVisible] = useState(false);
  const [modalExitoVisible, setModalExitoVisible] = useState(false);
  const [folioCreado, setFolioCreado] = useState<string | null>(null);

  // Estados de proceso
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [recordingSeconds, setRecordingSeconds] = useState(0);
  const [isAudioRecording, setIsAudioRecording] = useState(false);

  // Timer para grabación de audio
  const timerRef = useRef<ReturnType<typeof setInterval> | null>(null);
  const folioCardRef = useRef<View>(null);

  // Obtener ubicación al montar
  useEffect(() => {
    (async () => {
      try {
        await requestPermission();
        const initialLocation = await getCurrentLocation();
        if (initialLocation) {
          setSelectedCoordinate((current) => applySuggestedCoordinate(current, initialLocation));
        }
      } catch (err) {
        console.warn('No se pudo obtener ubicación inicial', err);
      }
    })();
  }, []);

  // Manejo del temporizador de audio
  useEffect(() => {
    if (isAudioRecording) {
      timerRef.current = setInterval(() => {
        setRecordingSeconds((prev) => prev + 1);
      }, 1000);
    } else {
      if (timerRef.current) clearInterval(timerRef.current);
    }
    return () => {
      if (timerRef.current) clearInterval(timerRef.current);
    };
  }, [isAudioRecording]);

  const formatTimer = (totalSeconds: number) => {
    const mins = Math.floor(totalSeconds / 60);
    const secs = totalSeconds % 60;
    return `${mins.toString().padStart(2, '0')}:${secs.toString().padStart(2, '0')}`;
  };

  // Acciones de Paso 1 -> Paso 2
  const validarPaso1 = (): string | null => {
    if (!numeroContrato.trim()) return 'El número de contrato es obligatorio.';
    if (!nombre.trim()) return 'El nombre es obligatorio.';
    if (telefono.replace(/\D/g, '').length !== 10) return 'Ingresa un teléfono válido de 10 dígitos.';
    return null;
  };

  const handleNextStep = () => {
    const error = validarPaso1();
    setPaso1Error(error);
    if (error) return;
    updateProfileField('numeroContrato', numeroContrato.trim());
    updateProfileField('nombreCiudadano', nombre.trim());
    updateProfileField('telefonoCiudadano', telefono.replace(/\D/g, ''));
    setPaso(2);
  };

  // Iniciar / detener grabación en modal
  const handleToggleAudioRecording = async () => {
    if (!isAudioRecording) {
      setIsAudioRecording(true);
      setRecordingSeconds(0);
      try {
        await speech.startListening();
      } catch (e) {
        console.warn('Error al iniciar speech recognition', e);
      }
    } else {
      setIsAudioRecording(false);
      try {
        await speech.stopListening();
      } catch (e) {
        console.warn('Error al detener speech recognition', e);
      }
    }
  };

  // Confirmar audio y agregarlo a la descripción
  const handleSaveAudio = () => {
    setIsAudioRecording(false);
    if (speech.isListening) {
      speech.stopListening();
    }
    if (speech.transcript) {
      const nuevoTexto = descripcion
        ? `${descripcion} ${speech.transcript}`
        : speech.transcript;
      setDescripcion(nuevoTexto);
    }
    setModalAudioVisible(false);
  };

  // Selector de archivos / imágenes
  const addEvidenciaFromAsset = (asset: ImagePicker.ImagePickerAsset) => {
    const { name, mimeType } = evidenciaAttachmentFromAsset(asset);
    setEvidencias((prev) => [
      ...prev,
      { uri: asset.uri, tipo: TipoEvidencia.Inicial, name, mimeType, status: 'pending' },
    ]);
  };

  const pickFromCamera = async () => {
    const perm = await ImagePicker.requestCameraPermissionsAsync();
    if (!perm.granted) {
      showAlert('Permiso denegado', 'Se requiere acceso a la cámara.');
      return;
    }
    const res = await ImagePicker.launchCameraAsync({ mediaTypes: ['images'], quality: 0.7, allowsEditing: true });
    if (!res.canceled && res.assets[0]) addEvidenciaFromAsset(res.assets[0]);
  };

  const pickFromLibrary = async () => {
    const res = await ImagePicker.launchImageLibraryAsync({ mediaTypes: ['images'], quality: 0.7, allowsEditing: true });
    if (!res.canceled && res.assets[0]) addEvidenciaFromAsset(res.assets[0]);
  };

  const handlePickAttachment = () => {
    // En react-native-web, Alert.alert (y por lo tanto el selector con botones)
    // no hace nada, así que en web se abre el selector de archivos directamente.
    if (Platform.OS === 'web') {
      void pickFromLibrary();
      return;
    }
    showAlert('Adjuntar evidencia', 'Selecciona el origen del archivo', [
      { text: 'Cámara', onPress: () => { void pickFromCamera(); } },
      { text: 'Galería de fotos', onPress: () => { void pickFromLibrary(); } },
      { text: 'Cancelar', style: 'cancel' },
    ]);
  };

  const handleRemoveEvidencia = (uri: string) => {
    setEvidencias((prev) => prev.filter((e) => e.uri !== uri));
  };

  const handleSelectProblema = (label: string) => {
    setProblemaSeleccionado(label);
    setDescripcion(label === OTRO_PROBLEMA_LABEL ? '' : label);
  };

  const handleShareFolioCapture = async () => {
    if (!folioCardRef.current) return;
    try {
      const uri = await captureRef(folioCardRef, { format: 'png', quality: 0.9 });
      const disponible = await Sharing.isAvailableAsync();
      if (!disponible) {
        showAlert('No disponible', 'Compartir no está disponible en este dispositivo.');
        return;
      }
      await Sharing.shareAsync(uri);
    } catch (err) {
      console.warn('Error al compartir captura del folio', err);
      showAlert('Error', 'No se pudo generar la captura del folio.');
    }
  };

  const handleCopyFolio = async () => {
    if (!folioCreado) return;
    await Clipboard.setStringAsync(folioCreado);
    showAlert('Folio copiado', 'El folio se copió al portapapeles.');
  };

  const handleCoordinateChange = (next: Coordenadas) => {
    const selection = selectCoordinate(next);
    setSelectedCoordinate(selection.coordenada);
    setLocationConfirmed(selection.confirmada);
  };

  const handleUseMyLocation = async () => {
    const currentLocation = await getCurrentLocation();
    if (!currentLocation) return;
    const selection = selectCoordinate(currentLocation);
    setSelectedCoordinate(selection.coordenada);
    setLocationConfirmed(selection.confirmada);
  };

  const handleConfirmLocation = () => {
    if (selectedCoordinate) setLocationConfirmed(true);
  };

  // Enviar reporte final
  const handleSubmitReport = async () => {
    if (!problemaSeleccionado) {
      showAlert('Selecciona un problema', 'Elige el tipo de problema antes de enviar.');
      return;
    }

    if (problemaSeleccionado === OTRO_PROBLEMA_LABEL && descripcion.trim().length < MIN_DESCRIPCION_OTRO_LENGTH) {
      showAlert(
        'Descripción muy corta',
        `Describe el incidente con al menos ${MIN_DESCRIPCION_OTRO_LENGTH} caracteres.`
      );
      return;
    }

    const coords = getConfirmedReportLocation(selectedCoordinate, locationConfirmed);
    const direccionLimpia = direccion.trim();
    if (!coords && direccionLimpia.length < 8) {
      showAlert('Dirección requerida', 'Agrega una dirección de referencia cuando no puedas confirmar la ubicación en el mapa.');
      return;
    }

    setIsSubmitting(true);
    setEvidenceUploadComplete(false);
    // Marcar evidencias como subiendo
    setEvidencias(prev => prev.map(e => ({ ...e, status: 'uploading' as const })));

    try {
      const problema = PROBLEMAS_FRECUENTES.find((p) => p.label === problemaSeleccionado)!;

      const payload = {
        tipoProblema: problema.tipoProblema,
        categoria: problemaSeleccionado,
        descripcion: descripcion.trim(),
        latitud: coords?.latitud ?? 0,
        longitud: coords?.longitud ?? 0,
        direccion: direccionLimpia || undefined,
        numeroContrato: numeroContrato.trim(),
        nombreCiudadano: nombre.trim(),
        telefonoCiudadano: telefono.replace(/\D/g, ''),
      };

      let reporteId: number | null = null;
      let uploadToken: string | null = null;
      let allEvidenceSynced = true;

      try {
        const reporteCreado = await reportesService.create(payload);
        reporteId = reporteCreado.id;
        uploadToken = reporteCreado.uploadToken;
        setFolioCreado(reporteCreado.folio);

        // Subir evidencias si existen usando el token de subida
        if (evidencias.length > 0 && uploadToken) {
          for (let i = 0; i < evidencias.length; i++) {
            const ev = evidencias[i];
            try {
              await reportesService.uploadEvidenciaCiudadano(
                reporteId,
                {
                  uri: ev.uri,
                  name: ev.name,
                  type: ev.mimeType,
                },
                ev.tipo,
                uploadToken
              );
              // Marcar como sincronizada
              setEvidencias(prev => prev.map((e, idx) => idx === i ? { ...e, status: 'synced' as const } : e));
            } catch (e) {
              console.warn('Error subiendo evidencia', e);
              allEvidenceSynced = false;
              setEvidencias(prev => prev.map((e, idx) => idx === i ? { ...e, status: 'failed' as const, error: 'Error al subir' } : e));
            }
          }
        }
      } catch (apiError) {
        // Encolar offline - el reporte y las evidencias se sincronizarán luego
        await addToQueue(payload, evidencias.map(e => ({ uri: e.uri, tipo: e.tipo, name: e.name, mimeType: e.mimeType })));
        allEvidenceSynced = false;
        // Marcar evidencias como pendientes de sincronización
        setEvidencias(prev => prev.map(e => ({ ...e, status: 'pending' as const })));
      }

      // Mostrar modal de éxito solo si todo se subió correctamente
      if (allEvidenceSynced) {
        setEvidenceUploadComplete(true);
        setModalExitoVisible(true);
      } else {
        // Mostrar estado de evidencias pendientes
        showAlert(
          'Reporte creado',
          reporteId 
            ? 'El reporte se creó correctamente, pero algunas evidencias no pudieron subirse. Se reintentarían automáticamente cuando haya conexión.'
            : 'El reporte se guardó en el dispositivo. Se enviará cuando haya conexión.'
        );
      }
    } catch (e) {
      showAlert('Error', 'Ocurrió un error al procesar el reporte. Inténtalo de nuevo.');
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleFinishSuccess = () => {
    setModalExitoVisible(false);
    // Volver a Inicio o consultar
    navigation.navigate('Inicio');
  };

  return (
    <SafeAreaView style={styles.safeArea}>
      <StatusBar barStyle="light-content" backgroundColor={COLORS.electricBlue} />
      <KeyboardAvoidingView
        style={styles.keyboardContainer}
        behavior={Platform.OS === 'ios' ? 'padding' : undefined}
      >
        <View style={styles.mainContainer}>
          {/* Cabecera Azul Oficial de Figma */}
          <View style={styles.headerArea}>
            {/* Botón de retroceso opcional en paso 2 */}
            {paso === 2 && (
              <TouchableOpacity
                style={styles.headerBackButton}
                onPress={() => setPaso(1)}
                activeOpacity={0.7}
              >
                <Ionicons name="arrow-back" size={20} color={COLORS.white} />
              </TouchableOpacity>
            )}

            {/* Píldora del paso */}
            <View style={styles.stepBadge}>
              <Text style={styles.stepBadgeText}>Paso {paso} de 2</Text>
            </View>

            {/* Título de la cabecera */}
            <Text style={styles.headerTitle}>Nuevo reporte</Text>

            {/* Subtítulo según el paso */}
            <Text style={styles.headerSubtitle}>
              {paso === 1
                ? 'Completa los datos del reporte para continuar con el siguiente paso.'
                : 'Completa la descripción y adjunta archivos o grabaciones para que podamos revisar tu caso.'}
            </Text>
          </View>

          {/* Tarjeta / Hoja Blanca Redondeada Inferior */}
          <View style={styles.sheetContainer}>
            <ScrollView
              style={styles.scroll}
              contentContainerStyle={styles.scrollContent}
              keyboardShouldPersistTaps="handled"
              showsVerticalScrollIndicator={false}
            >
              {paso === 1 ? (
                /* =================== PASO 1 DE 2 =================== */
                <View style={styles.stepContent}>
                  {/* Campo: Número de contrato */}
                  <View style={styles.fieldGroup}>
                    <Text style={styles.fieldLabel}>Número de contrato *</Text>
                    <View style={styles.inputWrapper}>
                      <View style={styles.inputIconContainer}>
                        <MaterialCommunityIcons name="pound" size={20} color={COLORS.primary} />
                      </View>
                      <TextInput
                        style={styles.textInput}
                        value={numeroContrato}
                        onChangeText={setNumeroContrato}
                        placeholder="ej. T001 o 123456"
                        placeholderTextColor={COLORS.textTertiary}
                        keyboardType="default"
                        autoCapitalize="characters"
                        autoCorrect={false}
                      />
                    </View>
                  </View>

                  {/* Campo: Nombre */}
                  <View style={styles.fieldGroup}>
                    <Text style={styles.fieldLabel}>Nombre *</Text>
                    <View style={styles.inputWrapper}>
                      <View style={styles.inputIconContainer}>
                        <Ionicons name="person-outline" size={19} color={COLORS.primary} />
                      </View>
                      <TextInput
                        style={styles.textInput}
                        value={nombre}
                        onChangeText={setNombre}
                        placeholder="ej. Juan Pérez"
                        placeholderTextColor={COLORS.textTertiary}
                        autoCapitalize="words"
                      />
                    </View>
                  </View>

                  {/* Campo: Teléfono */}
                  <View style={styles.fieldGroup}>
                    <Text style={styles.fieldLabel}>Teléfono *</Text>
                    <View style={styles.inputWrapper}>
                      <View style={styles.inputIconContainer}>
                        <Ionicons name="call-outline" size={19} color={COLORS.primary} />
                      </View>
                      <TextInput
                        style={styles.textInput}
                        value={telefono}
                        onChangeText={setTelefono}
                        placeholder="10 dígitos"
                        placeholderTextColor={COLORS.textTertiary}
                        keyboardType="phone-pad"
                        maxLength={14}
                      />
                    </View>
                  </View>

                  {paso1Error ? <Text style={styles.locationError}>{paso1Error}</Text> : null}

                  <View style={styles.bottomActions}>
                    {/* Botón Siguiente ➔ */}
                    <TouchableOpacity
                      style={styles.nextButton}
                      onPress={handleNextStep}
                      activeOpacity={0.88}
                    >
                      <Text style={styles.nextButtonText}>Siguiente</Text>
                      <Ionicons name="arrow-forward" size={18} color={COLORS.white} style={styles.buttonArrow} />
                    </TouchableOpacity>

                    <Text style={styles.footerNote}>
                      Tus datos se usarán solo para este reporte.
                    </Text>
                  </View>
                </View>
              ) : (
                /* =================== PASO 2 DE 2 =================== */
                <View style={styles.stepContent}>
                  {/* Campo: Selector de problema frecuente */}
                  <View style={styles.fieldGroup}>
                    <Text style={styles.fieldLabel}>¿Cuál es el problema? *</Text>
                    <View style={styles.problemasGrid}>
                      {PROBLEMAS_FRECUENTES.map((problema) => (
                        <Chip
                          key={problema.label}
                          label={problema.label}
                          selected={problemaSeleccionado === problema.label}
                          onPress={() => handleSelectProblema(problema.label)}
                        />
                      ))}
                    </View>

                    {problemaSeleccionado === OTRO_PROBLEMA_LABEL && (
                      <>
                        <View style={[styles.inputWrapper, styles.textAreaWrapper, styles.otroDescripcionWrapper]}>
                          <TextInput
                            style={styles.textAreaInput}
                            value={descripcion}
                            onChangeText={setDescripcion}
                            placeholder={`Describe el incidente (mínimo ${MIN_DESCRIPCION_OTRO_LENGTH} caracteres).`}
                            placeholderTextColor={COLORS.textTertiary}
                            multiline
                            numberOfLines={5}
                            maxLength={MAX_DESCRIPCION_LENGTH}
                            textAlignVertical="top"
                          />
                        </View>
                        <Text style={styles.locationHint}>
                          {descripcion.trim().length}/{MIN_DESCRIPCION_OTRO_LENGTH} caracteres mínimos
                        </Text>
                      </>
                    )}
                  </View>

                  <View style={styles.fieldGroup}>
                    <Text style={styles.fieldLabel}>Ubicación del incidente</Text>
                    <Text style={styles.locationHint}>
                      Ajusta el pin al punto exacto y confirma la ubicación.
                    </Text>

                    <ReporteLocationMap
                      coordinate={selectedCoordinate}
                      onCoordinateChange={handleCoordinateChange}
                      editable
                    />

                    <TouchableOpacity
                      style={styles.locationButton}
                      onPress={handleUseMyLocation}
                      disabled={isLocating}
                      activeOpacity={0.78}
                    >
                      {isLocating ? (
                        <ActivityIndicator size="small" color={COLORS.actionBlue} />
                      ) : (
                        <Ionicons name="locate-outline" size={18} color={COLORS.actionBlue} />
                      )}
                      <Text style={styles.locationButtonText}>Mi ubicación</Text>
                    </TouchableOpacity>

                    {locationError ? (
                      <Text style={styles.locationError}>{locationError}. Puedes elegir el punto manualmente en el mapa.</Text>
                    ) : null}

                    {selectedCoordinate ? (
                      <Text style={styles.coordinatesText}>
                        {selectedCoordinate.latitud.toFixed(6)}, {selectedCoordinate.longitud.toFixed(6)}
                      </Text>
                    ) : (
                      <Text style={styles.locationError}>Selecciona un punto en el mapa o indica una dirección abajo.</Text>
                    )}

                    <TouchableOpacity
                      style={[
                        styles.confirmLocationButton,
                        locationConfirmed && styles.confirmLocationButtonActive,
                      ]}
                      onPress={handleConfirmLocation}
                      disabled={!selectedCoordinate}
                      activeOpacity={0.8}
                    >
                      <Ionicons
                        name={locationConfirmed ? 'checkmark-circle' : 'pin-outline'}
                        size={18}
                        color={locationConfirmed ? COLORS.white : COLORS.actionBlue}
                      />
                      <Text
                        style={[
                          styles.confirmLocationText,
                          locationConfirmed && styles.confirmLocationTextActive,
                        ]}
                      >
                        {locationConfirmed ? 'Ubicación confirmada' : 'Confirmar ubicación'}
                      </Text>
                    </TouchableOpacity>
                  </View>

                  <View style={styles.fieldGroup}>
                    <Text style={styles.fieldLabel}>Dirección de referencia {locationConfirmed ? '(opcional)' : '*'}</Text>
                    <View style={[styles.inputWrapper, styles.textAreaWrapper]}>
                      <View style={[styles.inputIconContainer, { alignSelf: 'flex-start', paddingTop: 2 }]}>
                        <Ionicons name="location-outline" size={19} color={COLORS.primary} />
                      </View>
                      <TextInput
                        style={styles.textAreaInput}
                        value={direccion}
                        onChangeText={setDireccion}
                        placeholder="Calle, número, colonia o referencia"
                        placeholderTextColor={COLORS.textTertiary}
                        multiline
                        numberOfLines={3}
                        maxLength={300}
                        textAlignVertical="top"
                      />
                    </View>
                    {!locationConfirmed && (
                      <Text style={styles.locationHint}>
                        Obligatoria si no confirmas la ubicación en el mapa.
                      </Text>
                    )}
                  </View>

                  {/* Sección: Adjuntos */}
                  <View style={styles.fieldGroup}>
                    <Text style={styles.fieldLabel}>Adjuntos</Text>
                    <View style={styles.adjuntosRow}>
                      {/* Tarjeta Adjuntar archivo */}
                      <TouchableOpacity
                        style={styles.adjuntoCard}
                        onPress={handlePickAttachment}
                        activeOpacity={0.78}
                      >
                        <View style={styles.adjuntoCircle}>
                          <Ionicons name="attach" size={24} color={COLORS.white} />
                        </View>
                        <Text style={styles.adjuntoText}>Adjuntar archivo</Text>
                      </TouchableOpacity>

                      {/* Tarjeta Grabar audio: solo aplica cuando se describe el problema a mano ("Otro") */}
                      {problemaSeleccionado === OTRO_PROBLEMA_LABEL && (
                        <TouchableOpacity
                          style={styles.adjuntoCard}
                          onPress={() => {
                            setModalAudioVisible(true);
                            setIsAudioRecording(false);
                            setRecordingSeconds(0);
                          }}
                          activeOpacity={0.78}
                        >
                          <View style={styles.adjuntoCircle}>
                            <Ionicons name="mic" size={22} color={COLORS.white} />
                          </View>
                          <Text style={styles.adjuntoText}>Grabar audio</Text>
                        </TouchableOpacity>
                      )}
                    </View>

                    {/* Previsualización de archivos adjuntos */}
                    {evidencias.length > 0 && (
                      <View style={styles.previewGrid}>
                        {evidencias.map((ev, index) => (
                          <View key={ev.uri + index} style={styles.previewItem}>
                            <Image source={{ uri: ev.uri }} style={styles.previewImage} />
                            <View style={[
                              styles.statusBadge,
                              ev.status === 'synced' && styles.statusSynced,
                              ev.status === 'uploading' && styles.statusUploading,
                              ev.status === 'failed' && styles.statusFailed,
                              ev.status === 'pending' && styles.statusPending,
                            ]}>
                              {ev.status === 'synced' && <Ionicons name="checkmark-circle" size={12} color={COLORS.white} />}
                              {ev.status === 'uploading' && <ActivityIndicator size="small" color={COLORS.white} />}
                              {ev.status === 'failed' && <Ionicons name="alert-circle" size={12} color={COLORS.white} />}
                              {ev.status === 'pending' && <Ionicons name="time-outline" size={12} color={COLORS.white} />}
                            </View>
                            <TouchableOpacity
                              style={styles.previewDelete}
                              onPress={() => handleRemoveEvidencia(ev.uri)}
                              disabled={ev.status === 'uploading'}
                            >
                              <Ionicons name="close" size={14} color={COLORS.white} />
                            </TouchableOpacity>
                          </View>
                        ))}
                      </View>
                    )}
                  </View>

                  {/* Texto de aviso */}
                  <Text style={styles.noticeText}>
                    Revisaremos tu reporte y te responderemos lo antes posible.
                  </Text>

                  {/* Botón Enviar reporte */}
                  <TouchableOpacity
                    style={[styles.nextButton, isSubmitting && styles.buttonDisabled]}
                    onPress={handleSubmitReport}
                    disabled={isSubmitting}
                    activeOpacity={0.88}
                  >
                    {isSubmitting ? (
                      <ActivityIndicator color={COLORS.white} size="small" />
                    ) : (
                      <Text style={styles.nextButtonText}>Enviar reporte</Text>
                    )}
                  </TouchableOpacity>
                </View>
              )}
            </ScrollView>
          </View>
        </View>

        {/* ================= MODAL CREAR REPORTES 4: GRABACIÓN DE AUDIO ================= */}
        <Modal
          visible={modalAudioVisible}
          transparent
          animationType="fade"
          onRequestClose={() => setModalAudioVisible(false)}
        >
          <View style={styles.modalOverlay}>
            <View style={styles.audioModalCard}>
              {/* Encabezado del modal de audio */}
              <View style={styles.audioModalHeader}>
                <View style={styles.audioStatusLeft}>
                  <View style={styles.cyanDot} />
                  <Text style={styles.audioActiveText}>Grabación activa</Text>
                </View>
                <View style={styles.liveBadge}>
                  <View style={styles.redDot} />
                  <Text style={styles.liveBadgeText}>En vivo</Text>
                </View>
              </View>

              {/* Tarjeta Azul de Grabación con Botón Stop */}
              <View style={styles.recordingBox}>
                <TouchableOpacity
                  style={styles.stopButton}
                  onPress={handleToggleAudioRecording}
                  activeOpacity={0.8}
                >
                  {isAudioRecording ? (
                    <View style={styles.stopSquare} />
                  ) : (
                    <Ionicons name="mic" size={28} color={COLORS.white} />
                  )}
                </TouchableOpacity>

                <Text style={styles.recordingTitle}>
                  {isAudioRecording ? 'Grabando . . .' : 'Toca para iniciar'}
                </Text>
                <Text style={styles.recordingSubtitle}>
                  {isAudioRecording
                    ? 'Toca el botón para parar la grabación'
                    : 'Toca el micrófono para comenzar a dictar'}
                </Text>
              </View>

              {/* Fila de estatus inferior: Audio activo y temporizador */}
              <View style={styles.audioMetaRow}>
                <View style={styles.audioActiveRow}>
                  <Ionicons name="mic-outline" size={18} color={COLORS.cyan} />
                  <Text style={styles.audioActiveRowText}>Audio activo</Text>
                </View>
                <Text style={styles.timerText}>{formatTimer(recordingSeconds)}</Text>
              </View>

              {/* Transcripción en tiempo real si existe */}
              {speech.transcript ? (
                <Text style={styles.transcriptPreview} numberOfLines={2}>
                  &quot;{speech.transcript}&quot;
                </Text>
              ) : null}

              {/* Botón Siguiente ➔ para guardar el audio */}
              <TouchableOpacity
                style={styles.nextButton}
                onPress={handleSaveAudio}
                activeOpacity={0.88}
              >
                <Text style={styles.nextButtonText}>Siguiente</Text>
                <Ionicons name="arrow-forward" size={18} color={COLORS.white} style={styles.buttonArrow} />
              </TouchableOpacity>
            </View>
          </View>
        </Modal>

        {/* ================= MODAL CREAR REPORTES 3: ÉXITO ================= */}
        <Modal
          visible={modalExitoVisible}
          transparent
          animationType="fade"
          onRequestClose={handleFinishSuccess}
        >
          <View style={styles.modalOverlay}>
            <View style={styles.successModalCard}>
              {/* Gran círculo de confirmación */}
              <View style={styles.successOuterCircle}>
                <View style={styles.successInnerCircle}>
                  <Ionicons name="checkmark" size={38} color={COLORS.white} />
                </View>
              </View>

              {/* Píldora ENVIADO CON ÉXITO */}
              <View style={styles.successBadge}>
                <Text style={styles.successBadgeText}>ENVIADO CON ÉXITO</Text>
              </View>

              {/* Título de agradecimiento */}
              <Text style={styles.successTitle}>Gracias por su reporte</Text>

              {/* Mensaje */}
              <Text style={styles.successMessage}>
                En breve se asignará una cuadrilla para atender su solicitud
              </Text>

              {/* Folio: guárdalo antes de salir */}
              {folioCreado && (
                <View style={styles.folioSection}>
                  <View ref={folioCardRef} collapsable={false} style={styles.folioCard}>
                    <Text style={styles.folioCardLabel}>Tu folio</Text>
                    <Text style={styles.folioCardValue}>{folioCreado}</Text>
                  </View>
                  <Text style={styles.folioHint}>Guarda este folio para dar seguimiento a tu reporte.</Text>
                  <View style={styles.folioActionsRow}>
                    <TouchableOpacity
                      style={styles.folioActionButton}
                      onPress={handleShareFolioCapture}
                      activeOpacity={0.8}
                    >
                      <Ionicons name="share-outline" size={18} color={COLORS.actionBlue} />
                      <Text style={styles.folioActionText}>Compartir captura</Text>
                    </TouchableOpacity>
                    <TouchableOpacity
                      style={styles.folioActionButton}
                      onPress={handleCopyFolio}
                      activeOpacity={0.8}
                    >
                      <Ionicons name="copy-outline" size={18} color={COLORS.actionBlue} />
                      <Text style={styles.folioActionText}>Copiar folio</Text>
                    </TouchableOpacity>
                  </View>
                </View>
              )}

              {/* Divisor */}
              <View style={styles.successDivider} />

              {/* Botón Finalizar ➔ */}
              <TouchableOpacity
                style={styles.finishButton}
                onPress={handleFinishSuccess}
                activeOpacity={0.88}
              >
                <Text style={styles.finishButtonText}>Finalizar</Text>
                <Ionicons name="arrow-forward" size={18} color={COLORS.white} style={styles.buttonArrow} />
              </TouchableOpacity>
            </View>
          </View>
        </Modal>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
};

const styles = StyleSheet.create({
  safeArea: {
    flex: 1,
    backgroundColor: COLORS.electricBlue,
  },
  keyboardContainer: {
    flex: 1,
  },
  mainContainer: {
    flex: 1,
    backgroundColor: COLORS.electricBlue,
  },
  headerArea: {
    paddingHorizontal: SPACING.xl,
    paddingTop: SPACING.md,
    paddingBottom: SPACING.xl,
    alignItems: 'center',
    position: 'relative',
  },
  headerBackButton: {
    position: 'absolute',
    left: SPACING.lg,
    top: SPACING.md,
    width: 36,
    height: 36,
    borderRadius: 18,
    backgroundColor: 'rgba(255, 255, 255, 0.2)',
    alignItems: 'center',
    justifyContent: 'center',
  },
  stepBadge: {
    backgroundColor: 'rgba(255, 255, 255, 0.22)',
    paddingHorizontal: 16,
    paddingVertical: 4,
    borderRadius: BORDER_RADIUS.full,
    marginBottom: SPACING.sm,
  },
  stepBadgeText: {
    color: COLORS.white,
    fontSize: FONT_SIZES.xs,
    fontWeight: FONT_WEIGHTS.semibold,
  },
  headerTitle: {
    fontSize: 26,
    fontWeight: FONT_WEIGHTS.bold,
    color: COLORS.white,
    marginBottom: SPACING.xs,
    textAlign: 'center',
  },
  headerSubtitle: {
    fontSize: FONT_SIZES.sm,
    color: 'rgba(255, 255, 255, 0.9)',
    textAlign: 'center',
    lineHeight: 20,
    maxWidth: 320,
  },
  sheetContainer: {
    flex: 1,
    backgroundColor: COLORS.cardBg,
    borderTopLeftRadius: 32,
    borderTopRightRadius: 32,
    overflow: 'hidden',
  },
  scroll: {
    flex: 1,
  },
  scrollContent: {
    paddingHorizontal: SPACING.xl,
    paddingTop: SPACING.xl,
    paddingBottom: SPACING.xxl,
  },
  stepContent: {
    gap: SPACING.lg,
  },
  fieldGroup: {
    gap: 8,
  },
  fieldLabel: {
    fontSize: FONT_SIZES.sm,
    fontWeight: FONT_WEIGHTS.semibold,
    color: COLORS.primary,
  },
  inputWrapper: {
    flexDirection: 'row',
    alignItems: 'center',
    borderWidth: 1.5,
    borderColor: COLORS.cyan, // Borde cyan de Figma
    borderRadius: BORDER_RADIUS.lg,
    backgroundColor: COLORS.cardBg,
    paddingHorizontal: SPACING.md,
    height: 52,
  },
  inputIconContainer: {
    marginRight: SPACING.sm,
  },
  textInput: {
    flex: 1,
    fontSize: FONT_SIZES.md,
    color: COLORS.text,
    height: '100%',
  },
  textAreaWrapper: {
    height: 120,
    alignItems: 'flex-start',
    paddingVertical: SPACING.sm,
  },
  textAreaInput: {
    flex: 1,
    fontSize: FONT_SIZES.md,
    color: COLORS.text,
    width: '100%',
    height: '100%',
  },
  problemasGrid: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: SPACING.sm,
  },
  otroDescripcionWrapper: {
    marginTop: SPACING.sm,
  },
  adjuntosRow: {
    flexDirection: 'row',
    gap: SPACING.md,
  },
  adjuntoCard: {
    flex: 1,
    borderWidth: 1.5,
    borderColor: COLORS.cyan,
    borderRadius: 16,
    paddingVertical: SPACING.lg,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: COLORS.cardBg,
    gap: SPACING.sm,
  },
  adjuntoCircle: {
    width: 48,
    height: 48,
    borderRadius: 24,
    backgroundColor: COLORS.cyan,
    alignItems: 'center',
    justifyContent: 'center',
  },
  adjuntoText: {
    fontSize: FONT_SIZES.xs,
    fontWeight: FONT_WEIGHTS.semibold,
    color: COLORS.primary,
    textAlign: 'center',
  },
  previewGrid: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: SPACING.sm,
    marginTop: SPACING.sm,
  },
  previewItem: {
    width: 60,
    height: 60,
    borderRadius: 8,
    overflow: 'hidden',
    position: 'relative',
  },
  previewImage: {
    width: '100%',
    height: '100%',
  },
  previewDelete: {
    position: 'absolute',
    top: 2,
    right: 2,
    backgroundColor: 'rgba(0,0,0,0.6)',
    borderRadius: 10,
    width: 20,
    height: 20,
    alignItems: 'center',
    justifyContent: 'center',
  },
  locationHint: {
    fontSize: FONT_SIZES.xs,
    color: COLORS.textSecondary,
    lineHeight: 18,
  },
  locationButton: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: SPACING.xs,
    borderWidth: 1.5,
    borderColor: COLORS.cyan,
    borderRadius: BORDER_RADIUS.lg,
    paddingVertical: SPACING.sm,
    backgroundColor: COLORS.cardBg,
  },
  locationButtonText: {
    color: COLORS.actionBlue,
    fontSize: FONT_SIZES.sm,
    fontWeight: FONT_WEIGHTS.semibold,
  },
  locationError: {
    fontSize: FONT_SIZES.xs,
    color: COLORS.error,
    lineHeight: 18,
  },
  coordinatesText: {
    fontSize: FONT_SIZES.xs,
    color: COLORS.textSecondary,
    textAlign: 'center',
  },
  confirmLocationButton: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: SPACING.xs,
    borderWidth: 1.5,
    borderColor: COLORS.actionBlue,
    borderRadius: BORDER_RADIUS.lg,
    paddingVertical: SPACING.sm,
    backgroundColor: COLORS.cardBg,
  },
  confirmLocationButtonActive: {
    backgroundColor: COLORS.success,
    borderColor: COLORS.success,
  },
  confirmLocationText: {
    color: COLORS.actionBlue,
    fontSize: FONT_SIZES.sm,
    fontWeight: FONT_WEIGHTS.bold,
  },
  confirmLocationTextActive: {
    color: COLORS.white,
  },
  bottomActions: {
    marginTop: SPACING.lg,
    alignItems: 'center',
    gap: SPACING.sm,
  },
  nextButton: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: COLORS.actionBlue, // #017EF3
    width: '100%',
    height: 52,
    borderRadius: 16,
    shadowColor: COLORS.actionBlue,
    shadowOffset: { width: 0, height: 4 },
    shadowOpacity: 0.25,
    shadowRadius: 8,
    elevation: 3,
  },
  buttonDisabled: {
    opacity: 0.7,
  },
  nextButtonText: {
    color: COLORS.white,
    fontSize: FONT_SIZES.md,
    fontWeight: FONT_WEIGHTS.bold,
  },
  buttonArrow: {
    marginLeft: SPACING.xs,
  },
  footerNote: {
    fontSize: FONT_SIZES.xs,
    color: COLORS.textTertiary,
    textAlign: 'center',
  },
  noticeText: {
    fontSize: FONT_SIZES.xs,
    color: COLORS.textSecondary,
    textAlign: 'center',
    marginTop: SPACING.xs,
  },
  statusBadge: {
    position: 'absolute',
    top: 2,
    left: 2,
    width: 20,
    height: 20,
    borderRadius: 10,
    alignItems: 'center',
    justifyContent: 'center',
  },
  statusSynced: {
    backgroundColor: COLORS.success,
  },
  statusUploading: {
    backgroundColor: COLORS.warning,
  },
  statusFailed: {
    backgroundColor: COLORS.error,
  },
  statusPending: {
    backgroundColor: COLORS.primary,
  },

  // Modal Audio (Crear reportes 4)
  modalOverlay: {
    flex: 1,
    backgroundColor: 'rgba(15, 23, 42, 0.65)',
    justifyContent: 'center',
    alignItems: 'center',
    padding: SPACING.lg,
  },
  audioModalCard: {
    width: '100%',
    maxWidth: 340,
    backgroundColor: COLORS.cardBg,
    borderRadius: 28,
    padding: SPACING.lg,
    gap: SPACING.md,
    shadowColor: '#000',
    shadowOffset: { width: 0, height: 10 },
    shadowOpacity: 0.2,
    shadowRadius: 20,
    elevation: 10,
  },
  audioModalHeader: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  audioStatusLeft: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 6,
  },
  cyanDot: {
    width: 8,
    height: 8,
    borderRadius: 4,
    backgroundColor: COLORS.cyan,
  },
  audioActiveText: {
    fontSize: FONT_SIZES.xs,
    fontWeight: FONT_WEIGHTS.semibold,
    color: COLORS.cyanDark,
  },
  liveBadge: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 5,
    backgroundColor: COLORS.errorLight,
    paddingHorizontal: 8,
    paddingVertical: 2,
    borderRadius: BORDER_RADIUS.full,
  },
  redDot: {
    width: 6,
    height: 6,
    borderRadius: 3,
    backgroundColor: COLORS.error,
  },
  liveBadgeText: {
    fontSize: 10,
    fontWeight: FONT_WEIGHTS.bold,
    color: COLORS.error,
  },
  recordingBox: {
    backgroundColor: COLORS.primary, // #015BE0
    borderRadius: 20,
    paddingVertical: SPACING.xl,
    paddingHorizontal: SPACING.md,
    alignItems: 'center',
    gap: SPACING.xs,
  },
  stopButton: {
    width: 56,
    height: 56,
    borderRadius: 28,
    backgroundColor: 'rgba(255, 255, 255, 0.25)',
    borderWidth: 2,
    borderColor: 'rgba(255, 255, 255, 0.6)',
    alignItems: 'center',
    justifyContent: 'center',
    marginBottom: SPACING.xs,
  },
  stopSquare: {
    width: 18,
    height: 18,
    backgroundColor: COLORS.white,
    borderRadius: 4,
  },
  recordingTitle: {
    color: COLORS.white,
    fontSize: FONT_SIZES.lg,
    fontWeight: FONT_WEIGHTS.bold,
  },
  recordingSubtitle: {
    color: 'rgba(255, 255, 255, 0.8)',
    fontSize: FONT_SIZES.xs,
    textAlign: 'center',
  },
  audioMetaRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    paddingHorizontal: SPACING.xs,
  },
  audioActiveRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 4,
  },
  audioActiveRowText: {
    fontSize: FONT_SIZES.xs,
    color: COLORS.cyanDark,
    fontWeight: FONT_WEIGHTS.medium,
  },
  timerText: {
    fontSize: FONT_SIZES.xs,
    color: COLORS.textSecondary,
    fontWeight: FONT_WEIGHTS.semibold,
  },
  transcriptPreview: {
    fontSize: FONT_SIZES.xs,
    color: COLORS.textSecondary,
    fontStyle: 'italic',
    textAlign: 'center',
    paddingHorizontal: SPACING.xs,
  },

  // Modal Éxito (Crear reportes 3)
  successModalCard: {
    width: '100%',
    maxWidth: 330,
    backgroundColor: COLORS.cardBg,
    borderRadius: 28,
    padding: SPACING.xl,
    alignItems: 'center',
    gap: SPACING.sm,
    shadowColor: '#000',
    shadowOffset: { width: 0, height: 10 },
    shadowOpacity: 0.2,
    shadowRadius: 20,
    elevation: 10,
  },
  successOuterCircle: {
    width: 80,
    height: 80,
    borderRadius: 40,
    borderWidth: 4,
    borderColor: COLORS.cyan,
    alignItems: 'center',
    justifyContent: 'center',
    marginBottom: SPACING.xs,
  },
  successInnerCircle: {
    width: 62,
    height: 62,
    borderRadius: 31,
    backgroundColor: COLORS.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  successBadge: {
    borderWidth: 1,
    borderColor: COLORS.cyan,
    backgroundColor: COLORS.cyanLight,
    paddingHorizontal: 12,
    paddingVertical: 3,
    borderRadius: BORDER_RADIUS.full,
    marginBottom: 4,
  },
  successBadgeText: {
    fontSize: 10,
    fontWeight: FONT_WEIGHTS.bold,
    color: COLORS.primary,
    letterSpacing: 0.5,
  },
  successTitle: {
    fontSize: 20,
    fontWeight: FONT_WEIGHTS.bold,
    color: COLORS.primary,
    textAlign: 'center',
  },
  successMessage: {
    fontSize: FONT_SIZES.sm,
    color: COLORS.textSecondary,
    textAlign: 'center',
    lineHeight: 19,
    paddingHorizontal: SPACING.sm,
  },
  folioSection: {
    width: '100%',
    alignItems: 'center',
    gap: SPACING.sm,
  },
  folioCard: {
    width: '100%',
    alignItems: 'center',
    backgroundColor: COLORS.surfaceVariant,
    borderRadius: BORDER_RADIUS.lg,
    paddingVertical: SPACING.md,
    paddingHorizontal: SPACING.md,
  },
  folioCardLabel: {
    fontSize: FONT_SIZES.xs,
    fontWeight: FONT_WEIGHTS.semibold,
    color: COLORS.textSecondary,
    textTransform: 'uppercase',
    letterSpacing: 0.5,
  },
  folioCardValue: {
    fontSize: FONT_SIZES.xl,
    fontWeight: FONT_WEIGHTS.bold,
    color: COLORS.primary,
    marginTop: 4,
  },
  folioHint: {
    fontSize: FONT_SIZES.xs,
    color: COLORS.textSecondary,
    textAlign: 'center',
  },
  folioActionsRow: {
    flexDirection: 'row',
    gap: SPACING.sm,
    width: '100%',
  },
  folioActionButton: {
    flex: 1,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: 6,
    borderWidth: 1.5,
    borderColor: COLORS.cyan,
    borderRadius: BORDER_RADIUS.md,
    paddingVertical: SPACING.sm,
  },
  folioActionText: {
    fontSize: FONT_SIZES.xs,
    fontWeight: FONT_WEIGHTS.semibold,
    color: COLORS.actionBlue,
  },
  successDivider: {
    height: 1,
    backgroundColor: COLORS.border,
    width: '100%',
    marginVertical: SPACING.xs,
  },
  finishButton: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: COLORS.primary, // #015BE0
    width: '100%',
    height: 50,
    borderRadius: 16,
    marginTop: 4,
  },
  finishButtonText: {
    color: COLORS.white,
    fontSize: FONT_SIZES.md,
    fontWeight: FONT_WEIGHTS.bold,
  },
});
