async function loadSkills() {
  try {
    const skills = await ALown.api("/api/skills");
    const grid = ALown.qs("#skillsGrid");
    grid.innerHTML = "";
    if (!Array.isArray(skills) || skills.length === 0) {
      grid.innerHTML = '<div class="empty-text">لا توجد مهارات متاحة.</div>';
      return;
    }
    skills.forEach(function (skill) {
      const card = document.createElement("div");
      card.className = "skill-card";
      card.innerHTML =
        "<h3>" +
        ALown.escapeHtml(skill.name) +
        "</h3>" +
        "<p>" +
        (ALown.escapeHtml(skill.description) || "وصف غير متوفر") +
        "</p>" +
        '<button class="btn btn-outline btn-sm" data-run="' +
        ALown.escapeHtml(skill.name) +
        '">تشغيل</button>';
      grid.appendChild(card);
    });
  } catch (e) {
    ALown.toast(e.message, true);
  }
}

async function runSkill(name) {
  const inputEl = ALown.qs("#skillInput");
  const inputText = (inputEl && inputEl.value) ? inputEl.value.trim() : "";
  if (!inputText) {
    ALown.toast("الصق النص المستخرج من الـ OCR في المربع أولاً", true);
    return;
  }
  ALown.qs("#skillResultCard").classList.remove("hidden");
  ALown.qs("#skillResultText").textContent = "جارٍ تنفيذ المهارة...";
  try {
    const result = await ALown.api(
      "/api/skills/" + encodeURIComponent(name) + "/execute",
      { method: "POST", body: { input: inputText } }
    );
    ALown.qs("#skillResultText").textContent =
      (result && (result.result || result.output || result.message)) || "تم التنفيذ";
  } catch (e) {
    ALown.qs("#skillResultText").textContent = "فشل التنفيذ: " + e.message;
  }
}

function initSkills() {
  ALown.qs("#skillsGrid").addEventListener("click", function (e) {
    const btn = e.target.closest("[data-run]");
    if (btn) runSkill(btn.dataset.run);
  });
}

initSkills();

ALown.registerPage("skills", loadSkills);