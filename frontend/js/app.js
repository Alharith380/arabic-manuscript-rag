async function initApp() {
  ALown.loadApiKey();
  await ALown.checkApiKey();
  ALown.goToPage("dashboard");
}

initApp();