import type { AxiosResponse } from "axios";

/** 從 Content-Disposition 取出檔名（優先使用 RFC 5987 的 filename*=UTF-8''…） */
function fileNameFrom(disposition: string | undefined, fallback: string): string {
  if (!disposition) return fallback;
  const encoded = disposition.match(/filename\*=UTF-8''([^;]+)/i);
  if (encoded) return decodeURIComponent(encoded[1]);
  const plain = disposition.match(/filename="?([^";]+)"?/i);
  return plain ? plain[1] : fallback;
}

/** 將 responseType: 'blob' 的回應存成檔案 */
export function downloadBlob(res: AxiosResponse, fallbackName: string) {
  const name = fileNameFrom(res.headers["content-disposition"], fallbackName);
  const url = URL.createObjectURL(res.data as Blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = name;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}
