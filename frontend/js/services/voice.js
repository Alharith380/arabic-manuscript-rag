let mediaRecorder = null;
let audioChunks = [];
let isRecording = false;

function setRecording(on) {
  isRecording = on;
  ALown.qs("#recordBtn").classList.toggle("recording", on);
  ALown.qs("#recordLabel").textContent = on ? "تسجيل... اضغط للإيقاف" : "اضغط للتسجيل";
  ALown.qs("#recIndicator").style.display = on ? "block" : "none";
}

function triggerSpeechRecognition() {
  const SR = window.SpeechRecognition || window.webkitSpeechRecognition;
  if (!SR) {
    ALown.toast("التمييز الصوتي غير مدعوم في هذا المتصفح", true);
    return null;
  }
  const rec = new SR();
  rec.lang = "ar-SA";
  return rec;
}

async function sendAudio(file, searchAfter) {
  const statusEl = ALown.qs("#voiceStatus");
  const resultBox = ALown.qs("#voiceResult");
  const sourcesCard = ALown.qs("#voiceSourcesCard");
  statusEl.style.display = "block";
  statusEl.textContent = "جارٍ إرسال الملف الصوتي...";
  resultBox.classList.add("hidden");
  sourcesCard.classList.add("hidden");
  try {
    const formData = new FormData();
    formData.append("Audio", file);
    formData.append("SearchAfterTranscription", searchAfter ? "true" : "false");
    if (searchAfter) formData.append("TopK", "5");
    const result = await ALown.api("/api/audio/transcribe", {
      method: "POST",
      body: formData
    });
    statusEl.style.display = "none";
    if (result.error) {
      ALown.toast(result.error, true);
      return;
    }
    if (result.recognizedText) {
      ALown.qs("#voiceText").textContent = result.recognizedText;
      ALown.qs("#voiceLang").textContent = "اللغة المكتشفة: " + (result.detectedLanguage || "غير معروفة");
      resultBox.classList.remove("hidden");
    }
    if (result.sources && result.sources.length) {
      renderSources(ALown.qs("#voiceSourceList"), result.sources);
      sourcesCard.classList.remove("hidden");
    } else if (searchAfter) {
      ALown.qs("#voiceSourceList").innerHTML = '<div class="empty-text">لا توجد مصادر مرتبطة.</div>';
      sourcesCard.classList.remove("hidden");
    }
    ALown.toast("تم التفريغ الصوتي بنجاح");
  } catch (e) {
    statusEl.style.display = "none";
    ALown.toast(e.message, true);
  }
}

function initVoice() {
  const recordBtn = ALown.qs("#recordBtn");
  const uploadBtn = ALown.qs("#uploadAudioBtn");
  const audioInput = ALown.qs("#audioFileInput");

  recordBtn.addEventListener("click", function () {
    if (isRecording) {
      mediaRecorder.stop();
      return;
    }
    const rec = triggerSpeechRecognition();
    if (rec) {
      rec.start();
      setRecording(true);
      rec.onresult = function (event) {
        const transcript = event.results[0][0].transcript;
        setRecording(false);
        if (transcript) {
          const mockFile = new File([new Blob([transcript])], "speech.txt", { type: "text/plain" });
          mockFile.recognizedText = transcript;
          const searchAfter = ALown.qs("#searchAfterVoice").checked;
          sendAudio(mockFile, searchAfter);
        }
      };
      rec.onerror = function () {
        setRecording(false);
      };
      rec.onend = function () {
        setRecording(false);
      };
      return;
    }
    if (navigator.mediaDevices && navigator.mediaDevices.getUserMedia) {
      navigator.mediaDevices.getUserMedia({ audio: true }).then(function (stream) {
        mediaRecorder = new MediaRecorder(stream);
        audioChunks = [];
        mediaRecorder.ondataavailable = function (e) {
          audioChunks.push(e.data);
        };
        mediaRecorder.onstop = function () {
          const blob = new Blob(audioChunks, { type: "audio/webm" });
          const file = new File([blob], "recording.webm", { type: "audio/webm" });
          const searchAfter = ALown.qs("#searchAfterVoice").checked;
          sendAudio(file, searchAfter);
          stream.getTracks().forEach(function (t) {
            t.stop();
          });
          setRecording(false);
        };
        mediaRecorder.start();
        setRecording(true);
      }).catch(function () {
        ALown.toast("تعذر الوصول للميكروفون", true);
      });
    } else {
      ALown.toast("التسجيل غير مدعوم في هذا المتصفح", true);
    }
  });

  uploadBtn.addEventListener("click", function () {
    audioInput.click();
  });

  audioInput.addEventListener("change", function () {
    if (audioInput.files && audioInput.files[0]) {
      const searchAfter = ALown.qs("#searchAfterVoice").checked;
      sendAudio(audioInput.files[0], searchAfter);
    }
    audioInput.value = "";
  });

  ALown.qs("#voiceSourcesCard").addEventListener("click", function (e) {
    e.stopPropagation();
  });
}

initVoice();

ALown.registerPage("voice", function () {});