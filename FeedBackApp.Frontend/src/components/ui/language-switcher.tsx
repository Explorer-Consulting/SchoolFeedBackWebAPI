import { Button } from "@/components/ui/button";
import { useTranslation } from "react-i18next";

const LANGUAGES: { code: "hu" | "en" | "ro" | "de"; label: string }[] = [
  { code: "hu", label: "HU" },
  { code: "en", label: "EN" },
  { code: "ro", label: "RO" },
  { code: "de", label: "DE" },
];

export function LanguageSwitcher() {
  const { i18n, t } = useTranslation();

  return (
    <div
      data-language-switcher="true"
      role="group"
      aria-label={t("common.language")}
      className="inline-flex items-center gap-1 rounded-md border bg-background p-1"
    >
      {LANGUAGES.map((lang) => {
        const isActive = i18n.language === lang.code;
        return (
          <Button
            key={lang.code}
            type="button"
            size="sm"
            variant={isActive ? "default" : "ghost"}
            className="h-7 px-2.5 text-xs font-medium"
            onClick={() => i18n.changeLanguage(lang.code)}
          >
            {lang.label}
          </Button>
        );
      })}
    </div>
  );
}
