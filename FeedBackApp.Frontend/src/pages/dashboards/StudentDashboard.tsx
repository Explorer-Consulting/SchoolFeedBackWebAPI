import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useReviews } from "../../hooks/useReviews";
import { useAuthStore } from '@/hooks/useAuth'
import { useStudentContextStore } from "@/hooks/useStudentContext";
import { toStudentContext } from "@/utils/toStudentContext";
import { Navigate } from "react-router-dom";
import { FeedbackFormDynamic } from "@/components/feedback/FeedbackFormDynamic";
import { getUnansweredCount } from "@/utils/utils.ts"
import { useEffect, useState, useRef } from "react";
import { celebrateConfettiRed } from "@/utils/celebrate";
import QrCodeModal from "@/components/ui/qr-code-modal";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { tenant } from "@/tenant"

export default function StudentDashboard() {
  const user = useAuthStore((state) => state.user);

  const {
    selectedSurveyId,
    setSelectedSurveyId,
    context,
    setContext,
  } = useStudentContextStore();

  const {
    querySurveys,
    isLoadingSurveys,
    isErrorSurveys,
    refetchSurveys,
    questionnaires,
    isLoadingQuestionnaire,
    isErrorQuestionnaire,
    refetchQuestionnaires ,
    generateValidationToken,
    isGeneratingValidationToken } = useReviews(selectedSurveyId ?? undefined);
  
  const [validationToken, setValidationToken] = useState<string | null>(null);
  const requireValidation = import.meta.env.VITE_REQUIRE_VALIDATION === "true";

  useEffect(() => {
    if (!questionnaires) return;
    const ctx = toStudentContext(questionnaires);
    setContext(ctx);
  }, [questionnaires, setContext]);

  useEffect(() => {
    refetchSurveys();
  }, [refetchSurveys]);

  // stores the previous unanswered count, so we can detect the moment it drops from >0 to 0
  const prevUnansweredRef = useRef<number | null>(null);
  // stores the last survey we were looking at, so switching from an unfinished to an already-submitted one, doesn't trigger confetti
  const prevSurveyIdRef = useRef<string | null>(null);

  useEffect(() => {
    if (!context) return;

    const unanswered = getUnansweredCount(context);
    const prevUnanswered = prevUnansweredRef.current;
    const sameSurvey = prevSurveyIdRef.current === selectedSurveyId;

    if(sameSurvey && prevUnanswered !== null && prevUnanswered > 0 && unanswered === 0){
      celebrateConfettiRed();
    }
    
    prevUnansweredRef.current = unanswered;
    prevSurveyIdRef.current = selectedSurveyId;
  }, [context]);

  if (!user) {
    return <Navigate to="/" replace />;
  }

  if (user.role !== "Student") {
    return <Navigate to="/no-access" replace />
  }
  
  return (
    <main className="container mx-auto px-6 py-10 space-y-10">
      <header className="mb-8">
        <div className="flex flex-col md:flex-row items-center justify-between gap-6">
          <h1 className="text-2xl sm:text-3xl md:text-4xl font-bold tracking-tight text-zinc-800">
            Üdv, <span className="text-primary">{user.firstName}</span>!
          </h1>
          <img
            src={import.meta.env.VITE_DASHBOARD_IMAGE_PATH}
            className="block shrink-0 object-contain h-auto w-[120px] sm:w-[180px] md:w-[260px] lg:w-[320px] xl:w-[380px]"
          />
        </div>
      </header>

      <section className="space-y-6">
        <Card>
          <CardContent className="space-y-3 text-muted-foreground py-6">
            {tenant.studentIntro.paragraphs.map((text, i) => (
              <p key={i}>{text}</p>
            ))}
            {tenant.studentIntro.legalNotice && (
              <p>{tenant.studentIntro.legalNotice}</p>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader id="topList">
            <CardTitle>Kérdőívek listája</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2">
            {isErrorSurveys ? (
              <div role="alert" className="space-y-2">
                <p>Nem sikerült betölteni a kérdőívek listáját.</p>
                <Button onClick={() => refetchSurveys()}>Újrapróbálás</Button>
              </div>
            ) : isLoadingSurveys || !querySurveys ? (
              <p className="text-sm text-muted-foreground">Betöltés...</p>
            ) : (
              <ul className="space-y-2">
              {querySurveys.map(s => {
                const selected = selectedSurveyId === s.id;
                return (
                  <li key={s.id}>
                  <button
                  type="button"
                      onClick={() => setSelectedSurveyId(s.id)}
                      className={`w-full text-left px-3 py-2 rounded-md transition ${selected ? "bg-primary text-white" : "bg-muted hover:bg-accent"
                        }`}
                    >
                      <div className="font-medium">{s.title}</div>
                      {s.endDate && (
                        <div className="text-xs opacity-80">
                          Lejárat: {new Date(s.endDate).toLocaleDateString()}
                        </div>
                      )}
                      </button>
                      </li>
                    );
                  })}
                  {querySurveys.length === 0 && (
                    <li className="text-sm text-muted-foreground">Jelenleg nincs aktív kérdőív.</li>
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
              <CardTitle>Nincs kiválasztott kérdőív</CardTitle>
            </CardHeader>
            <CardContent className="text-muted-foreground py-4">
              Kérjük, válassz ki egy kérdőívet!
            </CardContent>
          </Card>
        ) : isErrorQuestionnaire ? (
          <Card>
            <CardContent className="space-y-2 py-4" role="alert">
              <p>Nem sikerült betölteni a kiválasztott kérdőívet.</p>
              <Button onClick={() => refetchQuestionnaires()}>Újrapróbálás</Button>
            </CardContent>
          </Card>
        ) : isLoadingQuestionnaire || !context ? (
          <p className="text-sm text-muted-foreground">A kérdőív betöltése...</p>
        ) : context.subjects.length > 0 ? (
          <>
            <Card>
              <CardContent className="py-4 text-muted-foreground">
                <p className="text-sm sm:text-base">
                  Kitöltetlen kérdőívek száma: <b><i>{getUnansweredCount(context)}</i></b>
                </p>
              </CardContent>
            </Card>
            <FeedbackFormDynamic
              subjects={context.subjects}
              teachersBySubject={context.teachersBySubject}
              evaluations={context.evaluations}
              onAfterChange={() => {
                refetchQuestionnaires();
              }}
            />
          </>
        ) : (
          <Card>
            <CardHeader>
              <CardTitle>Kérdőív kitöltve</CardTitle>
            </CardHeader>
            <CardContent className="text-muted-foreground py-4">
              <p>
              Ezt a kérdőívet már kitöltötted. Köszönjük a visszajelzést!
              </p>
                {requireValidation && getUnansweredCount(context) === 0 && (
                  <Button
                    disabled={isGeneratingValidationToken}
                    onClick={() => {
                      if(!selectedSurveyId || !user) return;
                      generateValidationToken(
                         {surveyId: selectedSurveyId, studentEmail: user.email},
                         {
                            onSuccess: (data) =>{
                              if(data?.validationToken){
                                setValidationToken(data.validationToken)
                              } else{
                                toast.error(data?.message ?? "Nem sikerült létrehozni a validációs QR-kódot")
                              }
                            },
                              onError: () => toast.error("Hiba történt a QR-kód létrehozásakor")
                         }
                      );
                    }}
                  >
                    QR kód megjelenítése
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
        title="Kérdőívek validálása"
        showActions={false}
      />
    </main>
  );

}