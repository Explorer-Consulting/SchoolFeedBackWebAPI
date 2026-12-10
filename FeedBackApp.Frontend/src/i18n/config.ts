import i18n from "i18next";
import { initReactI18next } from "react-i18next";
import hu from "./locales/hu.json";
import en from "./locales/en.json";
import ro from "./locales/ro.json";
import de from "./locales/de.json";

const STORAGE_KEY = "app_language";
const supportedLanguages = ["hu", "en", "ro", "de"] as const;
export type SupportedLanguage = (typeof supportedLanguages)[number];

function getInitialLanguage(): SupportedLanguage {
  const saved = localStorage.getItem(STORAGE_KEY);
  if (saved && (supportedLanguages as readonly string[]).includes(saved)) {
    return saved as SupportedLanguage;
  }

  const browserLang = navigator.language.split("-")[0].toLowerCase();
  if ((supportedLanguages as readonly string[]).includes(browserLang)) {
    return browserLang as SupportedLanguage;
  }

  return "en";
}

i18n.use(initReactI18next).init({
  resources: {
    hu: { translation: hu },
    en: { translation: en },
    ro: { translation: ro },
    de: { translation: de },
  },
  lng: getInitialLanguage(),
  fallbackLng: "en",
  interpolation: {
    escapeValue: false,
  },
});

i18n.on("languageChanged", (lng) => {
  localStorage.setItem(STORAGE_KEY, lng);
  document.documentElement.lang = lng;
});

document.documentElement.lang = i18n.language;

export default i18n;
