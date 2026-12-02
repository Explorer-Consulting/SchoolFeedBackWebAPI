import { useEffect, useState } from "react";
import { CardContent } from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { toast } from "sonner";
import { useReviews } from "@/hooks/useReviews";
import { parseExcel } from "@/utils/parseExcel";
import { useAuthStore } from "@/hooks/useAuth";
import { Navigate, useNavigate } from "react-router-dom";
import SavedSelfSignInLinks from "@/components/ui/saved-self-sign-in-links";
import { selfSignInLinkStorage } from "@/utils/selfSignInLinkStorage";
import QrCodeModal from "@/components/ui/qr-code-modal";
import { isDateValid } from "@/utils/utils";
import axios from "axios";

export default function AdminDashboard() {
  const navigate = useNavigate();
  const [startDate, setStartDate] = useState<Date | undefined>();
  const user = useAuthStore((s) => s.user);
  const [endDate, setEndDate] = useState<Date | undefined>();
  const [selectedQuestionnaireId, setSelectedQuestionnaireId] = useState<
    string | undefined
  >();
  const [title, setTitle] = useState<string>("");
  const [isQRModalOpen, setIsQRModalOpen] = useState(false);
  const [qrCodeUrl, setQrCodeUrl] = useState("");
  const [qrExpiresAt, setQrExpiresAt] = useState("");
  const [qrTitle, setQrTitle] = useState("");

  const {
    createQuestionnaires,
    isCreatingQuestionnaire,
    deleteQuestionnaire,
    isDeletingQuestionnaire,

    performGenerateReports,
    isGeneratingReports,
    performSendReports,
    isSendingReports,

    adminSurveys,
    isLoadingAdminSurveys,
    isErrorAdminSurveys,
    refetchAdminSurveys,
    enableSelfOptIn,
    isEnablingSelfOptIn,
    generateShareLink,
    isGeneratingShareLink,
  } = useReviews();

  useEffect(() => {
    refetchAdminSurveys();
  }, [refetchAdminSurveys]);

  const displayedQuestionnaires = adminSurveys;
  const [file, setFile] = useState<File | null>(null);

  const requireValidation = import.meta.env.VITE_REQUIRE_VALIDATION === "true";

  if (!user) {
    return <Navigate to="/" replace />;
  }

  if (user.role !== "Admin") {
    return <Navigate to="/no-access" replace />;
  }

  const handleFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;

    if (!/\.(xlsx|xls|xlsm)$/i.test(file.name)) {
      toast.warning(
        "Kérlek, tölts fel egy érvényes Excel fájlt (.xlsx vagy .xls).",
      );
      return;
    }
    setFile(file);
  };

  const sendQuestionnaires = async () => {
    if (!startDate || !endDate) {
      toast.warning("Kérlek, állítsd be mind a kezdő-, mind a záró dátumot.");
      return;
    }

    if (startDate >= endDate) {
      toast.warning(
        "A kezdő dátumnak korábbinak kell lennie, mint a záró dátum.",
      );
      return;
    }

    const today = new Date();
    today.setHours(0, 0, 0, 0);
    if (startDate < today) {
      toast.warning("A kezdő dátum nem lehet korábbi, mint a mai nap.");
      return;
    }

    if (!title) {
      toast.warning("Kérlek, add meg a címet.");
      return;
    }

    if (!file) {
      toast.warning("Kérlek, tölts fel egy Excel-fájlt.");
      return;
    }

    const startDay = startDate.toISOString().slice(0, 10);
    const endDay = endDate.toISOString().slice(0, 10);

    const startsAt = new Date(`${startDay}T00:00:00`).toISOString();
    const endsAt = new Date(`${endDay}T23:59:59.999`).toISOString();

    let payload;
    try {
      payload = await parseExcel(
        file,
        startsAt,
        endsAt,
        title,
      );
      payload = { ...payload, requireValidation };
    } catch (err) {
      console.error("Failed to parse Excel:", err);
      toast.error(
        err instanceof Error ? err.message : "Az Excel-fájl feldolgozása sikertelen."
      );
      return;
    }

    createQuestionnaires(payload, {
      onSuccess: () => {
        setStartDate(undefined);
        setEndDate(undefined);
        setTitle("");
        toast.success("A kérdőívek létrehozva!");
        refetchAdminSurveys();
      },
      onError: (error) => {
        if (axios.isAxiosError(error)) {
          const status = error.response?.status;

          if (status === 401) return;

          if (status === 403) {
            toast.error("A jelenlegi fiókkal nincs jogosultságod kérdőívet létrehozni.");
            return;
          }

          const message = error.response?.data?.message;
          if (status === 400 && typeof message === "string" && message.trim()) {
            toast.error(message);
            return;
          }

          if (!error.response) {
            toast.error("Nem sikerült elérni a szervert. Ellenőrizd a kapcsolatot, majd próbáld újra.");
            return;
          }
        }

        toast.error("A kérdőív létrehozása közben szerverhiba történt. Próbáld újra később.");
      },
    });
  };

  const deleteSelectedQuestionnaire = () => {
    if (!selectedQuestionnaireId) {
      toast.warning("Először válassz ki egy kérdőívet!");
      return;
    }
    deleteQuestionnaire(selectedQuestionnaireId, {
      onSuccess: () => {
        toast.success("A kérdőív törölve!");
        refetchAdminSurveys();
        setSelectedQuestionnaireId("");
      },
      onError: () => {
        toast.error("A kérdőív törlése sikertelen.");
      },
    });
  };

  const handleGenerateReports = () => {
    if (!selectedQuestionnaireId) {
      toast.warning("Először válassz ki egy kérdőívet!");
      return;
    }
    const questionnaireTemplateId = `questiontemplates_${selectedQuestionnaireId}`;
    performGenerateReports(questionnaireTemplateId, {
      onSuccess: () => {
        toast.success("Az összefoglalók sikeresen generálva lettek!");
        setSelectedQuestionnaireId("");
      },
      onError: () =>
        toast.error("Az összefoglalókat nem sikerült kigenerálni!"),
    });
  };

  const handleSendReports = () => {
    if (!selectedQuestionnaireId) {
      toast.warning("Először válassz ki egy kérdőívet!");
      return;
    }
    const questionnaireTemplateId = `questiontemplates_${selectedQuestionnaireId}`;
    performSendReports(questionnaireTemplateId, {
      onSuccess: () => {
        toast.success("Az összefoglalók küldése sikeres!");
        setSelectedQuestionnaireId("");
      },
      onError: () => toast.error("Az összefoglaló küldése sikertelen."),
    });
  };

  const handleGenerateQRCode = () => {
    if (!selectedQuestionnaireId) {
      toast.warning("Először válassz ki egy kérdőívet!");
      return;
    }

    // Enable self optin link generation
    enableSelfOptIn(selectedQuestionnaireId, {
      onSuccess: () => {
        const expirationMinutes = 525600 * 50; // 1 year * 50 = 50 year
        // Generate share link
        generateShareLink(
          { templateId: selectedQuestionnaireId, minutes: expirationMinutes },
          {
            onSuccess: (data: any) => {
              setQrCodeUrl(data.url);
              setQrExpiresAt(data.expiresAt);

              // find survey title for the modal
              const survey = (
                adminSurveys as Array<{ id: string; title: string }> | undefined
              )?.find((s) => s.id === selectedQuestionnaireId);

              const surveyTitle = survey?.title || selectedQuestionnaireId;
              setQrTitle(surveyTitle);

              setQrTitle(survey?.title || selectedQuestionnaireId);
              selfSignInLinkStorage.save({
                id: crypto.randomUUID(),
                templateId: selectedQuestionnaireId,
                templateTitle: surveyTitle,
                url: data.url,
                expiresAt: data.expiresAt,
                createdAt: new Date().toISOString(),
                expirationMinutes: expirationMinutes,
              });

              // open model
              setIsQRModalOpen(true);
              toast.success("QR kód generálva!");
            },
            onError: () => {
              toast.error("QR kód generálása sikertelen!");
            },
          },
        );
      },
      onError: () => {
        toast.error("Self opt-in engedélyezése sikertelen!");
      },
    });
  };

  return (
    <main className="container mx-auto px-4 sm:px-6 py-6 sm:py-10">
      <header className="mb-6 sm:mb-8 text-center sm:text-left">
        <h1 className="text-2xl sm:text-3xl font-bold">
          Adminisztrációs irányítófelület
        </h1>
        <p className="text-sm sm:text-base text-muted-foreground">
          Kezeld a visszajelzési időablakokat, a hozzáférést és az exportálást.
        </p>
      </header>

      <CardContent>
        <label className="block mb-1">Kezdő dátum:</label>
        <input
          type="date"
          className="border rounded p-2 w-full mb-4"
          value={isDateValid(startDate) ? startDate.toISOString().split("T")[0] : ""}
          onChange={(e) => setStartDate(new Date(e.target.value))}
        />

        <label className="block mb-1">Záró dátum:</label>
        <input
          type="date"
          className="border rounded p-2 w-full mb-4"
          value={isDateValid(endDate) ? endDate.toISOString().split("T")[0] : ""}
          onChange={(e) => setEndDate(new Date(e.target.value))}
        />

        <label className="block mb-1">Kérdőív címe:</label>
        <input
          type="text"
          className="border rounded p-2 w-full mb-4"
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          placeholder="Enter questionnaire title"
        />

        <label className="block mb-1">Excel feltöltése:</label>
        <input
          type="file"
          accept=".xlsx, .xls, .xlsm"
          className="border rounded p-2 w-full mb-4"
          onChange={handleFileChange}
        />
      </CardContent>

      <div className="mt-4 sm:mt-6 flex flex-col sm:flex-row gap-3 sm:gap-4">
        <Button
          className="w-full sm:w-auto"
          onClick={sendQuestionnaires}
          disabled={
            isCreatingQuestionnaire || !endDate || !startDate || !file || !title
          }
        >
          Kérdőívek létrehozása
        </Button>
      </div>

      <br />

      <CardContent>
        {isLoadingAdminSurveys && <p>Kérdőívek betöltése…</p>}
        {isErrorAdminSurveys && <p>Hiba a kérdőívek betöltése közben.</p>}
        <select
          className="border rounded p-2 w-full"
          value={selectedQuestionnaireId}
          onChange={(e) => setSelectedQuestionnaireId(e.target.value)}
        >
          <option value="">-- Válassz egy kérdőívet --</option>
          {displayedQuestionnaires?.map((q: any) => (
            <option key={q.id} value={q.id}>
              {q.title || q.id}
            </option>
          ))}
        </select>
      </CardContent>

      <div className="mt-4 sm:mt-6 flex flex-col gap-3 sm:flex-row sm:flex-wrap sm:gap-4">
          <Button
          className="w-full sm:w-auto"
          onClick={handleGenerateReports}
          disabled={
            !selectedQuestionnaireId ||
            isGeneratingReports ||
            isLoadingAdminSurveys
          }
        >
          Összefoglalók kigenerálása
        </Button>

        <Button
          className="w-full sm:w-auto"
          onClick={handleSendReports}
          disabled={
            !selectedQuestionnaireId ||
            isSendingReports ||
            isLoadingAdminSurveys
          }
        >
          Összefoglalók kiküldése
        </Button>

        <Button
          className="w-full sm:w-auto"
          onClick={deleteSelectedQuestionnaire}
          disabled={!selectedQuestionnaireId || isDeletingQuestionnaire || isLoadingAdminSurveys}
        >
          Kijelölt kérdőív törlése
        </Button>
        {requireValidation && (
          <Button
            className="w-full sm:w-auto"
            onClick={handleGenerateQRCode}
            disabled={
              !selectedQuestionnaireId ||
              isDeletingQuestionnaire ||
              isLoadingAdminSurveys
            }
          >
            QR kód generálása
          </Button>
        )}
        <Button
          type="button"
          className="w-full sm:w-auto"
          disabled={!selectedQuestionnaireId || isLoadingAdminSurveys}
          onClick={() => {
            if (selectedQuestionnaireId) {
              navigate(
                `/dashboard/admin/suggestions?surveyId=${encodeURIComponent(selectedQuestionnaireId)}`
              );
            }
          }}
        >
          Javaslatok elbírálása
        </Button>
      </div>
      {requireValidation && (
        <>
          <QrCodeModal
            isOpen={isQRModalOpen}
            onClose={() => setIsQRModalOpen(false)}
            url={qrCodeUrl}
            title={qrTitle}
            expiresAt={qrExpiresAt}
          />
          <CardContent>
            <SavedSelfSignInLinks />
          </CardContent>
        </>
      )}
    </main>
  );
}
