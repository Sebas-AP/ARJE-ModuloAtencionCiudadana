// Durable storage for evidence images queued offline on react-native-web.
// A `blob:` URI from the image picker only lives for the current page session,
// so it does not survive a reload while the report is still queued; this
// persists the bytes in IndexedDB instead so the offline queue can retry
// after a reload.

const DB_NAME = 'arje-images';
const STORE_NAME = 'images';
const DB_VERSION = 1;

interface StoredImage {
  id: string;
  data: string; // base64 data URL
  mimeType: string;
  timestamp: number;
}

let dbPromise: Promise<IDBDatabase> | null = null;

function getDB(): Promise<IDBDatabase> {
  if (dbPromise) return dbPromise;

  dbPromise = new Promise((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, DB_VERSION);
    request.onerror = () => reject(request.error);
    request.onsuccess = () => resolve(request.result);
    request.onupgradeneeded = (event) => {
      const db = (event.target as IDBOpenDBRequest).result;
      if (!db.objectStoreNames.contains(STORE_NAME)) {
        db.createObjectStore(STORE_NAME, { keyPath: 'id' });
      }
    };
  });

  return dbPromise;
}

export async function storeImageWeb(uri: string, id: string): Promise<string> {
  const response = await fetch(uri);
  const blob = await response.blob();

  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onloadend = async () => {
      const base64 = reader.result as string;
      try {
        const db = await getDB();
        const transaction = db.transaction(STORE_NAME, 'readwrite');
        const store = transaction.objectStore(STORE_NAME);
        const imageData: StoredImage = { id, data: base64, mimeType: blob.type, timestamp: Date.now() };
        const putRequest = store.put(imageData);
        putRequest.onsuccess = () => resolve(`indexeddb://${id}`);
        putRequest.onerror = () => reject(putRequest.error);
      } catch (error) {
        reject(error);
      }
    };
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(blob);
  });
}

export async function getImageWeb(id: string): Promise<string | null> {
  try {
    const db = await getDB();
    const transaction = db.transaction(STORE_NAME, 'readonly');
    const store = transaction.objectStore(STORE_NAME);

    return new Promise((resolve, reject) => {
      const request = store.get(id);
      request.onsuccess = () => {
        const result = request.result as StoredImage | undefined;
        resolve(result ? result.data : null);
      };
      request.onerror = () => reject(request.error);
    });
  } catch {
    return null;
  }
}

export async function deleteImageWeb(id: string): Promise<void> {
  try {
    const db = await getDB();
    const transaction = db.transaction(STORE_NAME, 'readwrite');
    transaction.objectStore(STORE_NAME).delete(id);
  } catch {
    // Ignore: best-effort cleanup.
  }
}
