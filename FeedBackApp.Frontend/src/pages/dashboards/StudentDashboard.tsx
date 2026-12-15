import { FeedbackFormDynamic } from "@/components/feedback/FeedbackFormDynamic";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { LanguageSwitcher } from "@/components/ui/language-switcher";
import QrCodeModal from "@/components/ui/qr-code-modal";
import { useAuthStore } from "@/hooks/useAuth";
import { useStudentContextStore } from "@/hooks/useStudentContext";
import { getStudentIntro } from "@/tenant";
import { celebrateConfettiRed } from "@/utils/celebrate";
import { toStudentContext } from "@/utils/toStudentContext";
import { getUnansweredCount } from "@/utils/utils.ts";
import { useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Navigate } from "react-router-dom";
import { toast } from "sonner";
import { useReviews } from "../../hooks/useReviews";

export default function StudentDashboard() {
  const { t, i18n } = useTranslation();
  const user = useAuthStore((state) => state.user);

  const { selectedSurveyId, setSelectedSurveyId, context, setContext } =
    useStudentContextStore();

  const {
    querySurveys,
    isLoadingSurveys,
    isErrorSurveys,
    refetchSurveys,
    questionnaires,
    isLoadingQuestionnaire,
    isErrorQuestionnaire,
    refetchQuestionnaires,
    generateValidationToken,
    isGeneratingValidationToken,
  } = useReviews(selectedSurveyId ?? undefined);

  const [validationToken, setValidationToken] = useState<string | null>(null);
  const requireValidation = import.meta.env.VITE_REQUIRE_VALIDATION === "true";

  const selectedSurvey = querySurveys?.find(
    (survey) => survey.id === selectedSurveyId,
  );

  const isInstitutionEvaluation =
    selectedSurvey?.isInstitutionEvaluation ?? false;

  useEffect(() => {
    if (!questionnaires) return;
    const ctx = toStudentContext(questionnaires);
    setContext(ctx);
  }, [questionnaires, setContext]);

  useEffect(() => {
    refetchSurveys();
  }, [refetchSurveys]);

  // Automatically select the only available institution survey.
  useEffect(() => {
    if (!querySurveys || querySurveys.length !== 1) {
      return;
    }

    const survey = querySurveys[0];

    if (survey.isInstitutionEvaluation && selectedSurveyId !== survey.id) {
      setSelectedSurveyId(survey.id);
    }
  }, [querySurveys, selectedSurveyId, setSelectedSurveyId]);

  const prevUnansweredRef = useRef<number | null>(null);
  const prevSurveyIdRef = useRef<string | null>(null);

  useEffect(() => {
    if (!context) return;

    const unanswered = getUnansweredCount(context);
    const prevUnanswered = prevUnansweredRef.current;
    const sameSurvey = prevSurveyIdRef.current === selectedSurveyId;

    if (
      sameSurvey &&
      prevUnanswered !== null &&
      prevUnanswered > 0 &&
      unanswered === 0
    ) {
      celebrateConfettiRed();
    }

    prevUnansweredRef.current = unanswered;
    prevSurveyIdRef.current = selectedSurveyId;
  }, [context, selectedSurveyId]);

  if (!user) {
    return <Navigate to="/" replace />;
  }

  if (user.role !== "Student") {
    return <Navigate to="/no-access" replace />;
  }

  const intro = getStudentIntro(i18n.language);

  return (
    <main className="container mx-auto px-6 py-10 space-y-10">
      <header className="mb-8">
        <div className="flex flex-col md:flex-row items-center justify-between gap-6">
          <h1 className="text-2xl sm:text-3xl md:text-4xl font-bold tracking-tight text-zinc-800">
            {t("student.welcome", { name: "" }).replace("!", "")}
            <span className="text-primary">{user.firstName}</span>!
          </h1>
          <div className="flex items-center gap-4">
            <img
              src={import.meta.env.VITE_DASHBOARD_IMAGE_PATH}
              className="block shrink-0 object-contain h-auto w-[120px] sm:w-[180px] md:w-[260px] lg:w-[320px] xl:w-[380px]"
            />
          </div>
        </div>
        <div className="mt-4 flex justify-end">
          <LanguageSwitcher />
        </div>
      </header>

      <section className="space-y-6">
        <Card>
          <CardContent className="space-y-3 text-muted-foreground py-6">
            {intro.paragraphs.map((text, i) => (
              <p key={i}>{text}</p>
            ))}
            {intro.legalNotice && <p>{intro.legalNotice}</p>}
          </CardContent>
        </Card>

        <Card>
          <CardHeader id="topList">
            <CardTitle>{t("student.surveysTitle")}</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2">
            {isErrorSurveys ? (
              <div role="alert" className="space-y-2">
                <p>{t("student.loadSurveysError")}</p>
                <Button onClick={() => refetchSurveys()}>
                  {t("student.retry")}
                </Button>
              </div>
            ) : isLoadingSurveys || !querySurveys ? (
              <p className="text-sm text-muted-foreground">
                {t("student.loading")}
              </p>
            ) : (
              <ul className="space-y-2">
                {querySurveys.map((s) => {
                  const selected = selectedSurveyId === s.id;
                  return (
                    <li key={s.id}>
                      <button
                        type="button"
                        onClick={() => setSelectedSurveyId(s.id)}
                        className={`w-full text-left px-3 py-2 rounded-md transition ${
                          selected
                            ? "bg-primary text-white"
                            : "bg-muted hover:bg-accent"
                        }`}
                      >
                        <div className="font-medium">{s.title}</div>
                        {s.endDate && (
                          <div className="text-xs opacity-80">
                            {t("student.deadline", {
                              date: new Date(s.endDate).toLocaleDateString(
                                i18n.language,
                              ),
                            })}
                          </div>
                        )}
                      </button>
                    </li>
                  );
                })}
                {querySurveys.length === 0 && (
                  <li className="text-sm text-muted-foreground">
                    {t("student.noActiveSurveys")}
                  </li>
                )}
              </ul>
            )}
          </CardContent>
        </Card>
      </section>

      <section className="space-y-6">
        {!selectedSurveyId ? (
          <Card>
            <CardHeader>
              <CardTitle>{t("student.noSurveySelectedTitle")}</CardTitle>
            </CardHeader>

            <CardContent className="text-muted-foreground py-4">
              {t("student.noSurveySelectedText")}
            </CardContent>
          </Card>
        ) : isErrorQuestionnaire ? (
          <Card>
            <CardContent className="space-y-2 py-4" role="alert">
              <p>{t("student.loadQuestionnaireError")}</p>
              <Button onClick={() => refetchQuestionnaires()}>
                {t("student.retry")}
              </Button>
            </CardContent>
          </Card>
        ) : isLoadingQuestionnaire || !context ? (
          <p className="text-sm text-muted-foreground">
            {t("student.loadingQuestionnaire")}
          </p>
        ) : context.subjects.length > 0 ? (
          <>
            {!isInstitutionEvaluation && (
              <Card>
                <CardContent className="py-4 text-muted-foreground">
                  <p className="text-sm sm:text-base">
                    {t("student.unansweredCount", {
                      count: getUnansweredCount(context),
                    })}
                  </p>
                </CardContent>
              </Card>
            )}

            <FeedbackFormDynamic
              subjects={context.subjects}
              teachersBySubject={context.teachersBySubject}
              evaluations={context.evaluations}
              isInstitutionEvaluation={isInstitutionEvaluation}
              onAfterChange={() => {
                refetchQuestionnaires();
              }}
            />
          </>
        ) : (
          <Card>
            <CardHeader>
              <CardTitle>{t("student.completedTitle")}</CardTitle>
            </CardHeader>
            <CardContent className="text-muted-foreground py-4">
              <p>{t("student.completedText")}</p>
              {requireValidation && getUnansweredCount(context) === 0 && (
                <Button
                  disabled={isGeneratingValidationToken}
                  onClick={() => {
                    if (!selectedSurveyId || !user) return;
                    generateValidationToken(
                      { surveyId: selectedSurveyId, studentEmail: user.email },
                      {
                        onSuccess: (data) => {
                          if (data?.validationToken) {
                            setValidationToken(data.validationToken);
                          } else {
                            // The backend message is English-only, so log it
                            // and show the translated text to the student.
                            console.error(
                              "Validation token error:",
                              data?.message,
                            );
                            toast.error(t("student.qrTokenFailed"));
                          }
                        },
                        onError: () => toast.error(t("student.qrTokenError")),
                      },
                    );
                  }}
                >
                  {t("student.showQrCode")}
                </Button>
              )}
            </CardContent>
          </Card>
        )}
      </section>
      <QrCodeModal
        isOpen={!!validationToken}
        onClose={() => setValidationToken(null)}
        url={JSON.stringify({ id: validationToken })}
        title={t("student.validateModalTitle")}
        showActions={false}
      />
    </main>
  );
}
