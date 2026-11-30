export async function decodeQrFromImageFile(file: File): Promise<string> {
  const url = URL.createObjectURL(file);
  try {
    const image = new Image();
    await new Promise<void>((resolve, reject) => {
      image.onload = () => resolve();
      image.onerror = () =>
        reject(new Error("Không mở được ảnh. Vui lòng chọn ảnh QR hợp lệ."));
      image.src = url;
    });
    const canvas = document.createElement("canvas");
    // Bound decoding memory for large camera photos; this is an image-processing limit, not a business quota.
    const scale = Math.min(
      1,
      2048 / Math.max(image.naturalWidth, image.naturalHeight),
    );
    canvas.width = Math.max(1, Math.round(image.naturalWidth * scale));
    canvas.height = Math.max(1, Math.round(image.naturalHeight * scale));
    const context = canvas.getContext("2d", { willReadFrequently: true });
    if (!context) throw new Error("Trình duyệt không hỗ trợ đọc ảnh QR.");
    context.drawImage(image, 0, 0, canvas.width, canvas.height);
    const pixels = context.getImageData(0, 0, canvas.width, canvas.height);
    const { default: jsQR } = await import("jsqr");
    const result = jsQR(pixels.data, pixels.width, pixels.height);
    if (!result) throw new Error("Không đọc được mã QR từ ảnh này");
    return result.data;
  } finally {
    URL.revokeObjectURL(url);
  }
}
