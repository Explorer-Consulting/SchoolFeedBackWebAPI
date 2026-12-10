export type QuestionType =
  | "LikertScaleOneToFive"          
  | "MultinomialSingleChoice"       
  | "MultinomialSingleChoiceOther"  
  | "MultipleChoice"                
  | "OpenEnded"
  | "Number"
  | "Date"
  | "DropDown"
  | "FilteredDropDown";

export type QuestionID = `q${number}`;

export type QuestionDependency = {
  id:QuestionID;
  answerConditions: string[];
}

export type DropDownItem = {
  id: string;
  label: string;
  parentId?: string;
};

export type Question = {
  id: QuestionID;          
  text: string;        
  type: QuestionType;
  dependency?:QuestionDependency
  options?: string[];
  maxSelections?: number;
  dropDownItems?: DropDownItem[];
  allowOther?: boolean;
  category:string;
  description?:string;
  parentQuestionId?: QuestionID;
};

export type Survey = {
    id: string
    title: string
    endDate: string
}

export type EvaluationResponses = Record<QuestionID, string | string[]>;
export type Evaluation = {
    id: string;
    subject: string;
    teacher: string;
    questions:Question[];
    responses: EvaluationResponses;
}

export type QuestionnaireInterfaceLabels = {
    selectionHeading?: string;
    subjectLabel?: string;
    subjectPlaceholder?: string;
    teacherLabel?: string;
    teacherPlaceholder?: string;
    selectionHint?: string;
    selectionWarning?: string;
};

export type StudentContext = {
    class: string;
    subjects: string[];
    teachersBySubject: Record<string, string[]>;
    evaluations: Evaluation[];
    interfaceLabels?: QuestionnaireInterfaceLabels;
}