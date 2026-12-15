namespace ExamSphere.Api.Models;

public enum UserRole
{
    Administrator,
    Examiner,
    Student
}

public enum QuestionDifficulty
{
    Easy,
    Medium,
    Hard
}

public enum AttemptStatus
{
    InProgress,
    Submitted,
    AutoFinalized
}

public enum ActivityEventType
{
    TabSwitch,
    FocusLoss,
    FullscreenExit,
    CopyAttempt,
    PasteAttempt,
    ContextMenuAttempt,
    PrintScreenAttempt,
    NoFaceDetected,
    MultipleFaces,
    LookingAway,
    PhoneDetected,
    VoiceDetected,
    CameraOrMicBlocked
}
