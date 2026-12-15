import axios from "axios"

const API_URL = import.meta.env.VITE_API_BASE_URL

const apiClient = axios.create({
  baseURL: API_URL, 
  withCredentials: true,
  headers: {
    "Content-Type": "application/json",
  },
});

let redirectingToLogin = false;

apiClient.interceptors.response.use(
  (response) => response,
  (error) => {
    const status = error.response?.status;
    const onDashboard = window.location.pathname.startsWith("/dashboard/");

    if (onDashboard && status === 401 && !redirectingToLogin) {
      redirectingToLogin = true;

      sessionStorage.removeItem("auth");
      sessionStorage.removeItem("student_context");

      window.location.replace("/?loginRequired=1");
    }

    return Promise.reject(error);
  }
);

//LoginWithGoogle
export const LoginWithGoogle = async (idToken) => {
  const { data } = await apiClient.post("/auth/google", { IdToken: idToken });
  return data;
};
//LoginWithMicrosoft
export const LoginWithMicrosoft = async (idToken) => {
    const { data } = await apiClient.post('/auth/microsoft', { IdToken: idToken });
    return data;
};
//LoginWithLinkedIn
export const LoginWithLinkedIn = async (authCode) => {
    const { data } = await apiClient.post('/auth/linkedin', { AuthCode: authCode });
    return data;
};

//PerformGetSurveyData
export const GetQuestionnaires = async (id) => {
    const { data } = await apiClient.get(`/surveys/${id}`);
    return data;
};
//PerformGetSurveys -> for students
export const PerformGetSurveys = async () => {
    const { data } = await apiClient.get(`/surveys`);
    return data;
};
//PerformQuestionnaireCompilation
export const CreateQuestionnaires = async (payload) => {
    const { data } = await apiClient.post(`/surveys`, payload);
    return data;
};
//PerformGenerateReports
// `language` selects the language of the static report texts (hu, en, ro, de).
export const PerformGenerateReports = async (questionnaireTemplateId: string, language: string) => {
    const { data } = await apiClient.post(`/reports/${questionnaireTemplateId}`, null, {
        params: { language },
    });
    return data;
}
//PerformSendReports
// `language` selects the language of the report e-mails (hu, en, ro, de).
export const PerformSendReports = async (questionnaireTemplateId: string, language: string) => {
    const { data } = await apiClient.post(`/reports/send/${questionnaireTemplateId}`, null, {
        params: { language },
    });
    return data
};
//PerformQuestionnaireDeletion
export const DeleteQuestionnaire = async (questionnaireId) => {
    const { data } = await apiClient.delete(`/surveys/${questionnaireId}`);
    return data;
};
//PerformQuestionnaireUpdate
export const PerformQuestionnaireUpdate = async (id, payload) => {
    const { data } = await apiClient.patch(`/questionnaire/${id}`, payload);
    return data;
};
//PerformQuestionnaireSubmit
export const PerformQuestionnaireSubmit = async (id, payload) => {
    const { data } = await apiClient.post(`/questionnaire/${id}`, payload);
    return data;
}
//PerformGetSurveysAdmin
export const GetSurveysAdmin = async () => {
    const { data } = await apiClient.get(`/management/surveys`);
    return data;
};

// SendOTP - Sends OTP code to user's email
export const SendOTP = async (email: string): Promise<unknown> => {
    const { data } = await apiClient.post('/auth/otp/send', { email });
    return data;
};

// VerifyOTP - Verifies OTP code and logs in the user
export const VerifyOTP = async (email: string, code: string): Promise<unknown> => {
    const { data } = await apiClient.post('/auth/otp/verify', { email, code });
    return data;
};

export const GetQuestionnaireTemplatePreview = async (templateId) => {
    const { data } = await apiClient.get(`/questionnairetemplate/${templateId}/preview`); 
    return data;
};
// Enable self opt-in for a template (debug endpoint)
export const EnableSelfOptIn = async (templateId: string): Promise<unknown> => {
    const { data } = await apiClient.post(`/debug/templates/${templateId}/enable-optin`);
    return data;
};

// Generate share link for QR code
export const GenerateShareLink = async (
    templateId: string, 
    minutes: number = 525600 * 50 // one year * 50 = 50 year
): Promise<{ url: string; expiresAt: string }> => {
    const { data } = await apiClient.get(`/optin/share-link/${templateId}`, {
        params: { minutes }
    });
    return data;
};

// Self opt-in - creates a questionnaire instance for the authenticated user
export const SelfOptIn = async (templateId: string, optInToken: string): Promise<unknown> => {
    const { data } = await apiClient.post(`/templates/${templateId}/self-opt-in`, {
        optInToken: optInToken
    });
    return data;
};

// Generate Validation token for QR scan
export const GenerateValidationToken = async(surveyId: string, studentEmail: string) => {
    const { data } = await apiClient.post(`/surveys/${surveyId}/validation-token`, {studentEmail})
    return data;
}

export type SuggestionGroup = {
  questionId: string;
  questionText: string;
  parentItemId: string | null;
  normalizedKey: string;
  displayText: string;
  count: number;
  aliases: string[];
};

export const getPendingSuggestions = async (surveyId: string) => {
  const { data } = await apiClient.get<SuggestionGroup[]>(
    `/surveys/${surveyId}/suggestions`,
    { params: { status: "Pending" } }
  );

  return data;
};

type SuggestionTarget = Pick<
  SuggestionGroup,
  "questionId" | "parentItemId" | "normalizedKey"
>;

type ModerationResult = {
  success: boolean;
  itemId: string | null;
};

export const approveSuggestion = async (
  surveyId: string,
  group: SuggestionTarget,
  label: string
): Promise<ModerationResult> => {
  const { data } = await apiClient.post(
    `/surveys/${encodeURIComponent(surveyId)}/suggestions/approve`,
    { ...group, label }
  );
  return data;
};

export const mapSuggestion = async (
  surveyId: string,
  group: SuggestionTarget,
  targetItemId: string
): Promise<ModerationResult> => {
  const { data } = await apiClient.post(
    `/surveys/${encodeURIComponent(surveyId)}/suggestions/map`,
    { ...group, targetItemId }
  );
  return data;
};