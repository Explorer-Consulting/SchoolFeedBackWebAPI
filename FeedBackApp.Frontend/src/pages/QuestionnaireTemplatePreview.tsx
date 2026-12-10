import { useEffect, useMemo, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import DynamicQuestion from "@/components/feedback/DynamicQuestion";

import type { Question, QuestionID, QuestionType } from "@/models/StudentContext";
import { isNewCategory, isMulti } from "@/utils/feedBackFormHelper";

import { GetQuestionnaireTemplatePreview, SelfOptIn } from "@/api/ReviewApi";  
import { toast } from "sonner"; 
import { useAuthStore } from "@/hooks/useAuth";  
import { LanguageSwitcher } from "@/components/ui/language-switcher";
import { useTranslation } from "react-i18next";
import axios from "axios";

type BackendDropDownItem = {
  Id?: string;
  id?: string;
  Label?: string;
  label?: string;
}

type BackendQuestionTemplate = {
  Id?: string;
  id?: string;

  Question?: string;
  question?: string;

  Type?: number | string;
  type?: number | string;

  AnswerOptions?: string[];
  answerOptions?: string[];

  MaxSelections?: number | null;
  maxSelections?: number | null;

  DropDownItems?: BackendDropDownItem[];
  dropDownItems?: BackendDropDownItem[];

  Category?: string;
  category?: string;

  Description?: string;
  description?: string;
};

type PreviewResponse = {
  title?: string;
  Title?: string;

  questionTemplates?: BackendQuestionTemplate[];
  QuestionTemplates?: BackendQuestionTemplate[];

  selfEnrollmentAllowed?: boolean;
  SelfEnrollmentAllowed?: boolean;
};

function mapType(type: number | string | undefined): QuestionType {
  if (type == null) return "OpenEnded";

  if (typeof type === "number") {
    switch (type) {
      case 1: return "LikertScaleOneToFive";
      case 2: return "MultinomialSingleChoice";
      case 3: return "MultinomialSingleChoiceOther";
      case 4: return "MultipleChoice";
      case 5: return "OpenEnded";
      case 6: return "Number";
      case 7: return "Date";
      case 8: return "DropDown";
      case 9: return "FilteredDropDown";
      default: return "OpenEnded";
    }
  }

  const t = String(type);
  if (
    t === "LikertScaleOneToFive" ||
    t === "MultinomialSingleChoice" ||
    t === "MultinomialSingleChoiceOther" ||
    t === "MultipleChoice" ||
    t === "OpenEnded" ||
    t === "Number" ||
    t === "Date" ||
    t === "DropDown" ||
    t === "FilteredDropDown"
  ) {
    return t as QuestionType;
  }

  const n = Number(t);
  return Number.isNaN(n) ? "OpenEnded" : mapType(n);
}

function ReadonlyBlock({ children }: { children: React.ReactNode }) {
  return (
    <div
      aria-disabled
      style={{ pointerEvents: "none", userSelect: "none" }}
    >
      {children}
    </div>
  );
}

type PreviewErrorKey =
  | "preview.loadError"
  | "preview.linkExpired"
  | "preview.notFound"
  | "preview.selfEnrollmentNotAllowed";

// Map the backend status codes of the preview endpoint to translated messages.
// The backend returns English plain-text errors, so we never show them directly.
function toPreviewErrorKey(error: unknown): PreviewErrorKey {
  const status = axios.isAxiosError(error) ? error.response?.status : undefined;
  switch (status) {
    case 400:
    case 410:
      return "preview.linkExpired";
    case 403:
      return "preview.selfEnrollmentNotAllowed";
    case 404:
      return "preview.notFound";
    default:
      return "preview.loadError";
  }
}

export default function QuestionnaireTemplatePreview() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { t } = useTranslation();

  const [data, setData] = useState<PreviewResponse | null>(null);
  const [loading, setLoading] = useState(true);
  // Store the translation key (not the translated text), so the message
  // follows the selected interface language after a language switch.
  const [errorKey, setErrorKey] = useState<PreviewErrorKey | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [isEnrolling, setIsEnrolling] = useState(false);

  const user = useAuthStore((s) => s.user);


  useEffect(() => {
    if (!id) return;

    (async () => {
      try {
        setLoading(true);
        setErrorKey(null);
        const res = await GetQuestionnaireTemplatePreview(id);
        setData(res);
      } catch (e: unknown) {
        console.error("Template preview error:", e);
        setErrorKey(toPreviewErrorKey(e));
      } finally {
        setLoading(false);
      }
    })();
  }, [id, reloadKey]);

  const handleSelfOptIn = async () => {
    if (!id) return;
    
    // Check the user is logged in
    if (!user) {
      toast.error(t("preview.loginRequired"));
      navigate("/?returnTo=" + encodeURIComponent(window.location.pathname + window.location.search));
      return;
    }
    
    setIsEnrolling(true);
    
    try {
      // get token
      const urlParams = new URLSearchParams(window.location.search);
      const optInToken = urlParams.get('optin');
      
      if (!optInToken) {
        toast.error(t("preview.missingToken"));
        return;
      }
      
      // call api endpoint
      await SelfOptIn(id, optInToken);
      toast.success(t("preview.enrollSuccess"));
      
      // navigate to the dashboard
      navigate("/dashboard/student");
      
    } catch (error: unknown) {
      console.error("Self opt-in error:", error);

      const status = axios.isAxiosError(error) ? error.response?.status : undefined;

      if (status === 401) {
        toast.error(t("preview.loginRequired"));
        navigate("/?returnTo=" + encodeURIComponent(window.location.pathname + window.location.search));
      } else if (status === 403) {
        toast.error(t("preview.enrollNotAllowed"));
      } else if (status === 410) {
        toast.error(t("preview.enrollLinkExpired"));
      } else {
        toast.error(t("preview.enrollFailed"));
      }
    } finally {
      setIsEnrolling(false);
    }
  };


  // The title comes from the questionnaire configuration and is shown as is.
  const title = data?.title ?? data?.Title ?? t("preview.defaultTitle");
  const raw = useMemo(
    () => data?.questionTemplates ?? data?.QuestionTemplates ?? [],
    [data]
  );
  const selfEnrollmentAllowed =
    data?.selfEnrollmentAllowed ?? data?.SelfEnrollmentAllowed ?? false;

  const questions: Question[] = useMemo(
    () =>
      raw.map((q, i) => ({
        id: (q.Id ?? q.id ?? `q${i}`) as QuestionID,
        text: q.Question ?? q.question ?? "",
        type: mapType(q.Type ?? q.type),
        options: q.AnswerOptions ?? q.answerOptions ?? [],
        maxSelections: q.MaxSelections ?? q.maxSelections ?? undefined,
        dropDownItems: (q.DropDownItems ?? q.dropDownItems ?? []).map(
          (item) => ({
            id: item.Id ?? item.id ?? "",
            label: item.Label ?? item.label ?? "",
          })
        ),
        category: q.Category ?? q.category ?? "",
        description: (q.Description ?? q.description)?.trim() || undefined,
      })),
    [raw]
  );

  const languageBar = (
    <div className="flex justify-end">
      <LanguageSwitcher />
    </div>
  );

  if (loading) {
    return (
      <div className="p-6 max-w-4xl mx-auto space-y-4">
        {languageBar}
        <p className="text-muted-foreground">{t("preview.loading")}</p>
      </div>
    );
  }

  if (errorKey) {
    return (
      <div className="p-6 max-w-4xl mx-auto space-y-4">
        {languageBar}
        <div role="alert" className="space-y-2">
          <p className="text-red-600">{t(errorKey)}</p>
          {errorKey === "preview.loadError" && (
            <Button onClick={() => setReloadKey((k) => k + 1)}>
              {t("preview.retry")}
            </Button>
          )}
        </div>
      </div>
    );
  }

  /* ide irányítunk, ha nincs self enrollment */
  const REDIRECT_PATH = "/no-access";

  return (
    <div className="p-6 max-w-4xl mx-auto">
      <Card>
        <CardHeader>
          <CardTitle>{title}</CardTitle>
        </CardHeader>

        <CardContent className="space-y-6 opacity-40">
          {questions.map((q, idx) => {
            const showCategory = isNewCategory(questions, idx);

            return (
              <div key={q.id} className="space-y-2">
                {showCategory && (
                  <h3 className="text-xl font-semibold">{q.category}</h3>
                )}

                <ReadonlyBlock>
                  <DynamicQuestion
                    q={q}
                    index={idx + 1}
                    value={isMulti(q) ? [] : ""}
                    onChange={() => {}}
                    description={q.description}
                    readOnly
                  />
                </ReadonlyBlock>
              </div>
            );
          })}
        </CardContent>
      </Card>

    <div className="fixed inset-0 z-50 flex items-center justify-center backdrop-blur-[0.25px] bg-black/30">
        <div className="bg-background rounded-xl border shadow-xl p-6 w-full max-w-md text-center space-y-4">
          {languageBar}

          <h2 className="text-lg font-semibold">{t("preview.previewOnlyTitle")}</h2>

          <p className="text-sm text-muted-foreground">
            {selfEnrollmentAllowed
              ? t("preview.selfEnrollmentAvailable")
              : t("preview.selfEnrollmentNotAllowed")}
          </p>

          {selfEnrollmentAllowed ? (
            <Button
              className="
                w-full h-12 text-base font-semibold
                bg-gradient-to-r from-emerald-500 to-green-600
                hover:from-emerald-600 hover:to-green-700
                text-white
                shadow-lg shadow-emerald-500/30
              "
              onClick={handleSelfOptIn}
              disabled={isEnrolling}
            >
              {isEnrolling ? t("preview.enrollingButton") : t("preview.enrollButton")}
            </Button>
          ) : (
            <Button
              className="w-full h-11"
              onClick={() => navigate(REDIRECT_PATH)}
            >
              {t("preview.continueToInfo")}
            </Button>
          )}
        </div>
      </div>
    </div>
  );
}
