async function processImage(file) {
  const dropZone = ALown.qs("#dropZone");
  ALown.qs("#ocrProgress").classList.remove("hidden");
  ALown.qs("#ocrResult").classList.add("hidden");
  try {
    const formData = new FormData();
    formData.append("Image", file);
    const result = await ALown.api("/api/documents/process", {
      method: "POST",
      body: formData
    });
    ALown.qs("#ocrProgress").classList.add("hidden");
    ALown.qs("#ocrDocName").textContent = result.documentName || file.name;
    ALown.qs("#ocrChunkCount").textContent =
      "المقاطع المفهرسة: " + (result.chunkCount ?? 0);
    ALown.qs("#ocrText").textContent = result.extractedText || "لم يتم استخراج نص.";
    ALown.qs("#ocrResult").classList.remove("hidden");
    ALown.toast("تمت معالجة المخطوطة وفهرستها");
    loadStats();
  } catch (e) {
    ALown.qs("#ocrProgress").classList.add("hidden");
    ALown.toast(e.message, true);
  }
}

function initOCR() {
  const dropZone = ALown.qs("#dropZone");
  const input = ALown.qs("#ocrFileInput");

  dropZone.addEventListener("click", function () {
    input.click();
  });
  input.addEventListener("change", function () {
    if (input.files && input.files[0]) processImage(input.files[0]);
    input.value = "";
  });
  dropZone.addEventListener("dragover", function (e) {
    e.preventDefault();
    dropZone.classList.add("dragover");
  });
  dropZone.addEventListener("dragleave", function () {
    dropZone.classList.remove("dragover");
  });
  dropZone.addEventListener("drop", function (e) {
    e.preventDefault();
    dropZone.classList.remove("dragover");
    if (e.dataTransfer && e.dataTransfer.files[0]) {
      processImage(e.dataTransfer.files[0]);
    }
  });
}

initOCR();