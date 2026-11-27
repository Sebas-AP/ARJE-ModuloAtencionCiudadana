export interface PickedAsset {
  uri: string;
  mimeType?: string | null;
  fileName?: string | null;
}

export interface EvidenciaAttachment {
  name: string;
  mimeType: string;
}

/** Derives the real file name/MIME type of a picked asset instead of forcing .jpg/image/jpeg. */
export function evidenciaAttachmentFromAsset(asset: PickedAsset): EvidenciaAttachment {
  const extension = (asset.mimeType?.split('/')[1] ?? asset.fileName?.split('.').pop() ?? 'jpg').toLowerCase();
  const name = asset.fileName ?? `evidencia_${Date.now()}.${extension}`;
  const mimeType = asset.mimeType ?? `image/${extension === 'jpg' ? 'jpeg' : extension}`;
  return { name, mimeType };
}
