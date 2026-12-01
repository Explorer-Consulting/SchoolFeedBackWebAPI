# Dropdown Suggestion API Endpoints

Admin-only HTTP endpoints for listing and moderating student-submitted "Other" dropdown suggestions.

## Authentication & Common Behavior

- **Authorization**: All endpoints require `[RequireAdmin]` (valid Admin JWT in the `token` cookie). Non-admin or unauthenticated requests receive `403 Forbidden`.
- **Path parameter**: `{surveyId}` must be a valid GUID (`400 Bad Request` otherwise).
- **Grouping**: Suggestions are grouped by `(surveyId, questionId, parentItemId, normalizedKey)`. `normalizedKey` trims whitespace, collapses consecutive spaces, applies Unicode `FormC`, and lowercases invariant so casing/spacing differences merge into one group.
- **Error codes**: `400 Bad Request` (validation / duplicate / invalid state), `403 Forbidden` (not admin), `404 Not Found` (survey template, question, or pending group not found), `500 Internal Server Error`.

---

## 1. List Grouped Suggestions

`GET /api/surveys/{surveyId}/suggestions`

Returns grouped suggestions for a survey sorted from **most typed to least typed** (`count` descending, then `lastCreatedAt` descending). Each group's `aliases` list is also sorted from most typed to least typed.

### Query Parameters

| Name | Required | Default | Allowed Values |
| --- | --- | --- | --- |
| `status` | No | `Pending` | `Pending`, `Approved`, `Mapped`, `Rejected`, `All` (case-insensitive) |

### Response (`200 OK`)

```json
[
  {
    "surveyId": "8f4e0f1d-f0b3-4b33-aa2a-17bf8104dbd2",
    "questionId": "q2",
    "questionText": "Város",
    "parentItemId": "p1",
    "normalizedKey": "budapest",
    "displayText": "Budapest",
    "count": 4,
    "status": "Pending",
    "firstCreatedAt": "2026-11-28T10:00:00+00:00",
    "lastCreatedAt": "2026-11-28T10:15:00+00:00",
    "aliases": ["Budapest", "budapest", "BUDAPEST"],
    "suggestionIds": ["ddsugg_qnr1_q2", "ddsugg_qnr2_q2", "ddsugg_qnr3_q2", "ddsugg_qnr4_q2"]
  }
]
```

---

## 2. Approve Suggestion Group

`POST /api/surveys/{surveyId}/suggestions/approve`

Creates a new `DropDownItem` on the survey's `QuestionnaireTemplate` (and syncs `SurveyMetadata`), rewrites matching `Questionnaire` answers to the new item's ID, and marks all pending suggestions in the group as `Approved`.

### Request Body

```json
{
  "questionId": "q2",
  "parentItemId": "p1",
  "normalizedKey": "budapest",
  "label": "Budapest",
  "itemId": null,
  "targetParentItemId": null
}
```

- `questionId`, `normalizedKey`: required.
- `parentItemId`: required when targeting a `FilteredDropDown` group (omit/`null` for regular `DropDown`).
- `label` (optional): display label for the new dropdown item; defaults to the group's `displayText`.
- `itemId` (optional): custom `DropDownItem.Id`; auto-generated (`dd_<8-hex>`) if omitted.
- `targetParentItemId` (optional): overrides the parent item ID attached to the new `FilteredDropDown` item (defaults to `parentItemId`); must exist on the parent question.
- Returns `400 Bad Request` if an item with the same `itemId` or normalized `label` already exists on the question (use **Map** instead).

### Response (`200 OK`)

```json
{
  "success": true,
  "message": "Approved suggestion as 'Budapest' (dd_a1b2c3d4).",
  "status": "Approved",
  "itemId": "dd_a1b2c3d4",
  "itemLabel": "Budapest",
  "updatedSuggestions": 4,
  "updatedQuestionnaires": 4
}
```

---

## 3. Map Suggestion Group to Existing Item

`POST /api/surveys/{surveyId}/suggestions/map`

Rewrites matching `Questionnaire` answers to an existing `DropDownItem.Id` without modifying the template, and marks all pending suggestions in the group as `Mapped`.

### Request Body

```json
{
  "questionId": "q2",
  "parentItemId": "p1",
  "normalizedKey": "budapest",
  "targetItemId": "bp"
}
```

- `targetItemId`: must match an existing `DropDownItem.Id` on `questionId` (`400 Bad Request` otherwise).

### Response (`200 OK`)

```json
{
  "success": true,
  "message": "Mapped suggestion group to 'Budapest' (bp).",
  "status": "Mapped",
  "itemId": "bp",
  "itemLabel": "Budapest",
  "updatedSuggestions": 4,
  "updatedQuestionnaires": 4
}
```

---

## 4. Reject Suggestion Group

`POST /api/surveys/{surveyId}/suggestions/reject`

Marks all pending suggestions in the group as `Rejected`. Existing student answers in `Questionnaire` documents are left untouched so they continue to be counted as unknown answers in reports.

### Request Body

```json
{
  "questionId": "q2",
  "parentItemId": "p1",
  "normalizedKey": "budapest"
}
```

### Response (`200 OK`)

```json
{
  "success": true,
  "message": "Rejected 4 suggestion(s).",
  "status": "Rejected",
  "itemId": null,
  "itemLabel": null,
  "updatedSuggestions": 4,
  "updatedQuestionnaires": 0
}
```
