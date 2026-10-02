async function loadStats() {
  try {
    const stats = await ALown.api("/api/settings/stats");
    ALown.qs("#statDocs").textContent = stats.totalDocuments ?? 0;
    ALown.qs("#statProcessed").textContent = stats.processedDocuments ?? 0;
    ALown.qs("#statFailed").textContent = stats.failedDocuments ?? 0;
    ALown.qs("#statChunks").textContent = stats.totalChunks ?? 0;
    ALown.qs("#statVectors").textContent = stats.vectorStoreCount ?? 0;
    ALown.qs("#statTranscripts").textContent = stats.totalTranscripts ?? 0;
  } catch (e) {
    ALown.toast(e.message, true);
  }
}

async function exportKnowledgeBase(format) {
  try {
    ALown.toast("جاري تجهيز ملف التصدير...");
    const res = await fetch("/api/export/knowledge-base?format=" + encodeURIComponent(format), {
      headers: ALown.apiKey ? { "X-API-Key": ALown.apiKey } : {}
    });
    const isJson = (res.headers.get("content-type") || "").includes("application/json");
    if (!res.ok) {
      let message = "حدث خطأ أثناء التصدير";
      if (isJson) {
        const body = await res.json();
        message = body.detail || body.error || message;
      }
      if (res.status === 400 && message.indexOf("API Key") !== -1) {
        ALown.toast("المفتاح غير محدد. أدخله من الإعدادات أولاً", true);
        ALown.goToPage("settings");
        return;
      }
      throw new Error(message);
    }
    const contentDisposition = res.headers.get("content-disposition") || "";
    const match = /filename="([^"]+)"/.exec(contentDisposition);
    const fileName = match ? match[1] : ("knowledge-base." + (format === "markdown" ? "md" : "json"));
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
    ALown.toast("تم تصدير القاعدة المعرفية بنجاح");
  } catch (e) {
    ALown.toast(e.message, true);
  }
}

function initDashboard() {
  document.querySelectorAll("[data-export]").forEach(function (btn) {
    btn.addEventListener("click", function () {
      exportKnowledgeBase(btn.dataset.export);
    });
  });
}

initDashboard();

ALown.registerPage("dashboard", loadStats);