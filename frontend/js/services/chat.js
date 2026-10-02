function renderSources(container, sources) {
  container.innerHTML = "";
  if (!sources || sources.length === 0) return;
  sources.forEach(function (s) {
    const row = document.createElement("div");
    row.className = "source-card";
    row.innerHTML =
      '<div class="src-title"><span>' +
      ALown.escapeHtml(s.documentName || "مستند") +
      '</span><span class="label label-ok">قطعة ' +
      (s.chunkIndex ?? 0) +
      "</span></div>" +
      '<div class="src-meta">الصفحة ' +
      (s.pageNumber ?? "-") +
      " | درجة " +
      (s.score ? s.score.toFixed(3) : "-") +
      "</div>" +
      "<pre>" +
      ALown.escapeHtml(s.textPreview || "") +
      "</pre>";
    container.appendChild(row);
  });
}

function addMsg(role, text) {
  const container = ALown.qs("#chatHistory");
  const empty = ALown.qs("#chatEmpty");
  empty.classList.add("hidden");
  const row = document.createElement("div");
  row.className = "msg-row " + role;
  const bubble = document.createElement("div");
  bubble.className = "msg " + role;
  bubble.textContent = text;
  row.appendChild(bubble);
  container.appendChild(row);
  container.scrollTop = container.scrollHeight;
}

async function sendChat() {
  const input = ALown.qs("#chatInput");
  const text = input.value.trim();
  if (!text) return;
  input.value = "";
  addMsg("user", text);

  const typingRow = document.createElement("div");
  typingRow.className = "msg-row bot";
  typingRow.innerHTML = '<div class="msg bot typing"><span></span><span></span><span></span></div>';
  ALown.qs("#chatHistory").appendChild(typingRow);
  ALown.qs("#chatHistory").scrollTop = ALown.qs("#chatHistory").scrollHeight;

  const sendBtn = ALown.qs("#chatSendBtn");
  sendBtn.disabled = true;
  try {
    const result = await ALown.api("/api/chat", {
      method: "POST",
      body: { message: text }
    });
    typingRow.remove();
    addMsg("bot", result.answer || "لم أجد إجابة.");
    if (result.sources && result.sources.length) {
      ALown.qs("#chatSources").classList.remove("hidden");
      renderSources(ALown.qs("#sourceList"), result.sources);
    } else {
      ALown.qs("#chatSources").classList.add("hidden");
    }
  } catch (e) {
    typingRow.remove();
    addMsg("bot", "تعذر الحصول على إجابة: " + e.message);
  } finally {
    sendBtn.disabled = false;
  }
}

function initChat() {
  ALown.qs("#chatForm").addEventListener("submit", function (e) {
    e.preventDefault();
    sendChat();
  });
}

initChat();