import { useEffect, useRef, useState } from "react";
import { CardContent } from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { LanguageSwitcher } from "@/components/ui/language-switcher";
import { toast } from "sonner";
import { useTranslation } from "react-i18next";
import { useReviews } from "@/hooks/useReviews";
import {
  ExcelValidationError,
  parseExcel,
} from "@/utils/parseExcel";
import { useAuthStore } from "@/hooks/useAuth";
import { Navigate, useNavigate } from "react-router-dom";
import SavedSelfSignInLinks from "@/components/ui/saved-self-sign-in-links";
import { selfSignInLinkStorage } from "@/utils/selfSignInLinkStorage";
import QrCodeModal from "@/components/ui/qr-code-modal";
import axios from "axios";

export default function AdminDashboard() {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const [startDate, setStartDate] = useState("");
  const user = useAuthStore((s) => s.user);
  const [endDate, setEndDate] = useState("");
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
    generateShareLink,
  } = useReviews();

  useEffect(() => {
    refetchAdminSurveys();
  }, [refetchAdminSurveys]);

  const displayedQuestionnaires = adminSurveys;
  const [file, setFile] = useState<File | null>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);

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
      toast.warning(t("admin.invalidExcelFile"));
      return;
    }
    setFile(file);
  };

  const sendQuestionnaires = async () => {
    if (!startDate || !endDate) {
      toast.warning(t("admin.missingDates"));
      return;
    }

    if (startDate >= endDate) {
      toast.warning(t("admin.startBeforeEnd"));
      return;
    }

    if (!title) {
      toast.warning(t("admin.missingTitle"));
      return;
    }

    if (!file) {
      toast.warning(t("admin.missingFile"));
      return;
    }

    let payload;
    try {
      payload = await parseExcel(
        file,
        startDate,
        endDate,
        title,
      );
      payload = { ...payload, requireValidation };
    } catch (err) {
      console.error("Failed to parse Excel:", err);
      toast.error(
        err instanceof ExcelValidationError
          ? t(err.translationKey, err.values)
          : t("admin.excelParseFailed")
      );
      return;
    }

    createQuestionnaires(payload, {
      onSuccess: () => {
        setStartDate("");
        setEndDate("");
        setTitle("");
        toast.success(t("admin.questionnairesCreated"));
        refetchAdminSurveys();
      },
      onError: (error) => {
        if (axios.isAxiosError(error)) {
          const status = error.response?.status;

          if (status === 401) return;

          if (status === 403) {
            toast.error(t("admin.forbiddenCreate"));
            return;
          }

          const message = error.response?.data?.message;
          if (status === 400 && typeof message === "string" && message.trim()) {
            toast.error(message);
            return;
          }

          if (!error.response) {
            toast.error(t("admin.networkError"));
            return;
          }
        }

        toast.error(t("admin.createServerError"));
      },
    });
  };

  const deleteSelectedQuestionnaire = () => {
    if (!selectedQuestionnaireId) {
      toast.warning(t("admin.selectQuestionnaireFirst"));
      return;
    }
    deleteQuestionnaire(selectedQuestionnaireId, {
      onSuccess: () => {
        toast.success(t("admin.questionnaireDeleted"));
        refetchAdminSurveys();
        setSelectedQuestionnaireId("");
      },
      onError: () => {
        toast.error(t("admin.deleteFailed"));
      },
    });
  };

  const handleGenerateReports = () => {
    if (!selectedQuestionnaireId) {
      toast.warning(t("admin.selectQuestionnaireFirst"));
      return;
    }
    const questionnaireTemplateId = `questiontemplates_${selectedQuestionnaireId}`;
    // Reports are generated in the currently selected interface language.
    performGenerateReports({ questionnaireTemplateId, language: i18n.language }, {
      onSuccess: () => {
        toast.success(t("admin.reportsGenerated"));
        setSelectedQuestionnaireId("");
      },
      onError: () =>
        toast.error(t("admin.generateReportsFailed")),
    });
  };

  const handleSendReports = () => {
    if (!selectedQuestionnaireId) {
      toast.warning(t("admin.selectQuestionnaireFirst"));
      return;
    }
    const questionnaireTemplateId = `questiontemplates_${selectedQuestionnaireId}`;
    // Report e-mails are sent in the currently selected interface language.
    performSendReports({ questionnaireTemplateId, language: i18n.language }, {
      onSuccess: () => {
        toast.success(t("admin.reportsSent"));
        setSelectedQuestionnaireId("");
      },
      onError: () => toast.error(t("admin.sendReportsFailed")),
    });
  };

  const handleGenerateQRCode = () => {
    if (!selectedQuestionnaireId) {
      toast.warning(t("admin.selectQuestionnaireFirst"));
      return;
    }

    enableSelfOptIn(selectedQuestionnaireId, {
      onSuccess: () => {
        const expirationMinutes = 525600 * 50;
        generateShareLink(
          { templateId: selectedQuestionnaireId, minutes: expirationMinutes },
          {
            onSuccess: (data: any) => {
              setQrCodeUrl(data.url);
              setQrExpiresAt(data.expiresAt);

              const survey = (
                adminSurveys as Array<{ id: string; title: string }> | undefined
              )?.find((s) => s.id === selectedQuestionnaireId);

              const surveyTitle = survey?.title || selectedQuestionnaireId;
              setQrTitle(surveyTitle);

              selfSignInLinkStorage.save({
                id: crypto.randomUUID(),
                templateId: selectedQuestionnaireId,
                templateTitle: surveyTitle,
                url: data.url,
                expiresAt: data.expiresAt,
                createdAt: new Date().toISOString(),
                expirationMinutes: expirationMinutes,
              });

              setIsQRModalOpen(true);
              toast.success(t("admin.qrGenerated"));
            },
            onError: () => {
              toast.error(t("admin.qrGenerateFailed"));
            },
          },
        );
      },
      onError: () => {
        toast.error(t("admin.selfOptInFailed"));
      },
    });
  };

  return (
    <main className="container mx-auto px-4 sm:px-6 py-6 sm:py-10">
      <header className="mb-6 sm:mb-8 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 text-center sm:text-left">
        <div>
          <h1 className="text-2xl sm:text-3xl font-bold">
            {t("admin.title")}
          </h1>
          <p className="text-sm sm:text-base text-muted-foreground">
            {t("admin.subtitle")}
          </p>
        </div>
        <div className="flex justify-center sm:justify-end">
          <LanguageSwitcher />
        </div>
      </header>

      <CardContent>
        <label className="block mb-1">
          {t("admin.startDateLabel")}
        </label>
        <input
          type="date"
          className="border rounded p-2 w-full mb-4"
          value={startDate}
          onChange={(e) => setStartDate(e.target.value)}
        />

        <label className="block mb-1">
          {t("admin.endDateLabel")}
        </label>
        <input
          type="date"
          className="border rounded p-2 w-full mb-4"
          value={endDate}
          onChange={(e) => setEndDate(e.target.value)}
        />

        <label className="block mb-1">{t("admin.questionnaireTitleLabel")}</label>
        <input
          type="text"
          className="border rounded p-2 w-full mb-4"
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          placeholder={t("admin.questionnaireTitlePlaceholder")}
        />

        <label htmlFor="excel-upload" className="block mb-1">
          {t("admin.excelUploadLabel")}
        </label>
        <input
          id="excel-upload"
          ref={fileInputRef}
          type="file"
          accept=".xlsx, .xls, .xlsm"
          className="hidden"
          onChange={handleFileChange}
        />

        <div className="mb-4 flex flex-wrap items-center gap-3">
          <Button
            type="button"
            variant="outline"
            onClick={() => fileInputRef.current?.click()}
          >
            {t("adminExtras.chooseFile")}
          </Button>

          <span
            className="min-w-0 break-all text-sm text-muted-foreground"
            aria-live="polite"
          >
            {file?.name ?? t("adminExtras.noFileSelected")}
          </span>
        </div>
      </CardContent>

      <div className="mt-4 sm:mt-6 flex flex-col sm:flex-row gap-3 sm:gap-4">
        <Button
          className="w-full sm:w-auto"
          onClick={sendQuestionnaires}
          disabled={
            isCreatingQuestionnaire || !endDate || !startDate || !file || !title
          }
        >
          {t("admin.createQuestionnairesButton")}
        </Button>
      </div>

      <br />

      <CardContent>
        {isLoadingAdminSurveys && <p>{t("admin.loadingQuestionnaires")}</p>}
        {isErrorAdminSurveys && <p>{t("admin.loadingQuestionnairesError")}</p>}
        <select
          className="border rounded p-2 w-full"
          value={selectedQuestionnaireId}
          onChange={(e) => setSelectedQuestionnaireId(e.target.value)}
        >
          <option value="">{t("admin.selectQuestionnairePlaceholder")}</option>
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
          {t("admin.generateReportsButton")}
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
          {t("admin.sendReportsButton")}
        </Button>

        <Button
          className="w-full sm:w-auto"
          onClick={deleteSelectedQuestionnaire}
          disabled={!selectedQuestionnaireId || isDeletingQuestionnaire || isLoadingAdminSurveys}
        >
          {t("admin.deleteQuestionnaireButton")}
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
            {t("admin.generateQrButton")}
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
          {t("admin.reviewSuggestionsButton")}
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
