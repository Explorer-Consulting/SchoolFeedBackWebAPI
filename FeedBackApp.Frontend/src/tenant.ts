import type { SupportedLanguage } from "@/i18n/config";

export type StudentIntro = {
  paragraphs: string[];
  legalNotice?: string;
};

export type TenantDescription = {
  institutionName: string;
  studentIntro: { en: StudentIntro } & Partial<
    Record<SupportedLanguage, StudentIntro>
  >;
};

const FALLBACK_LANGUAGE: SupportedLanguage = "en";

export const tenant: TenantDescription = JSON.parse(
  import.meta.env.VITE_TENANT_DESCRIPTION,
);

export function getStudentIntro(language: string): StudentIntro {
  const code = language.split("-")[0].toLowerCase() as SupportedLanguage;
  return tenant.studentIntro[code] ?? tenant.studentIntro[FALLBACK_LANGUAGE];
}
