// Synthetic demo only: no real conversation or personal data.
export async function demoChatSample(): Promise<File[]> {
  const canvas = document.createElement("canvas");
  canvas.width = 760;
  canvas.height = 520;
  const ctx = canvas.getContext("2d");
  if (!ctx) throw new Error("Không tạo được ảnh mẫu");
  ctx.fillStyle = "#F4F7FC";
  ctx.fillRect(0, 0, 760, 520);
  ctx.fillStyle = "#0F2557";
  ctx.font = "bold 26px sans-serif";
  ctx.fillText("HỘI THOẠI GIẢ LẬP — DEMO MOGUARD", 24, 55);
  ctx.font = "24px sans-serif";
  [
    "Người lạ: Tôi tự xưng là cán bộ công an.",
    "Người lạ: Chuyển tiền vào tài khoản tạm giữ",
    "để phục vụ điều tra ngay hôm nay.",
    "Người lạ: Không được báo cho người nhà.",
    "Người dùng: Tôi cần gọi người thân xác minh.",
  ].forEach((line, i) => ctx.fillText(line, 24, 130 + i * 60));
  const blob = await new Promise<Blob>((resolve, reject) =>
    canvas.toBlob(
      (b) => (b ? resolve(b) : reject(new Error("Không tạo được ảnh PNG"))),
      "image/png",
    ),
  );
  return [new File([blob], "moguard-demo-police.png", { type: "image/png" })];
}
