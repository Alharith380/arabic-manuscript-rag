function initSettings() {
  ALown.qs("#settingsSaveKey").addEventListener("click", async function () {
    const key = ALown.qs("#settingsApiKey").value.trim();
    if (!key) {
      ALown.toast("أدخل المفتاح أولاً", true);
      return;
    }
    try {
      await ALown.api("/api/settings/api-key", {
        method: "POST",
        body: { apiKey: key }
      });
      ALown.setApiKey(key);
      ALown.qs("#settingsApiKey").value = "";
      ALown.qs("#settingsKeyStatus").textContent = "تم حفظ المفتاح وتفعيله.";
      ALown.qs("#settingsKeyStatus").style.color = "var(--green-dark)";
      ALown.checkApiKey();
      ALown.toast("تم حفظ مفتاح API");
    } catch (e) {
      ALown.qs("#settingsKeyStatus").textContent =
        "فشل الحفظ: " + e.message;
      ALown.qs("#settingsKeyStatus").style.color = "var(--red)";
    }
  });
}

initSettings();

ALown.registerPage("settings", function () {});