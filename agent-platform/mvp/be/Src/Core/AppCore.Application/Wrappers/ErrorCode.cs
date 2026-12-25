namespace AppCore.Application.Wrappers
{
    public enum ErrorCode : short
    {
        ModelStateNotValid = 0,
        FieldDataInvalid = 1,
        NotFound = 2,
        AccessDenied = 3,
        ErrorInIdentity = 4,
        Exception = 5,
        BadRequest = 6,
        Warning = 7,
        NotImplemented = 8,

        InvalidCredentials = 1001,
        AccountLocked = 1002,
        TokenExpired = 1003,
        RefreshTokenExpired = 1004,
        AccountInactive = 1005,
        TwoFactorRequired = 1006,

        AuthAccessDenied = 1101,
        InsufficientPermission = 1102,
        RoleNotFound = 1103,
        Forbidden = 1104,

        UserNotFound = 1201,
        UserAlreadyExists = 1202,
        UserUpdateFailed = 1203,
        UserDeleteFailed = 1204,
        InvalidPassword = 1205,
        PasswordTooWeak = 1206,

        TenantNotFound = 1301,
        TenantInactive = 1302,
        ConfigNotFound = 1303,

        DuAnNotFound = 2001,
        DuAnAlreadyExists = 2002,
        DuAnUpdateFailed = 2003,
        DuAnDeleteFailed = 2004,
        DuAnHasHoDan = 2005,

        HoDanNotFound = 2101,
        HoDanAlreadyExists = 2102,
        HoDanUpdateFailed = 2103,
        HoDanDeleteFailed = 2104,

        ThuaDatNotFound = 2201,
        ThuaDatAlreadyExists = 2202,
        ThuaDatUpdateFailed = 2203,
        ThuaDatDeleteFailed = 2204,

        PhuongAnNotFound = 2301,
        PhuongAnAlreadyExists = 2302,
        PhuongAnUpdateFailed = 2303,
        PhuongAnDeleteFailed = 2304,
        PhuongAnDaDuyet = 2305,

        TaiDinhCuNotFound = 2401,
        TaiDinhCuAlreadyExists = 2402,
        TaiDinhCuUpdateFailed = 2403,
        TaiDinhCuDeleteFailed = 2404,

        QuyetDinhNotFound = 3001,
        QuyetDinhAlreadyExists = 3002,
        QuyetDinhUpdateFailed = 3003,
        QuyetDinhDeleteFailed = 3004,
        QuyetDinhDaSuDung = 3005,

        DonGiaDatNotFound = 3101,
        DonGiaDatAlreadyExists = 3102,
        DonGiaDatUpdateFailed = 3103,
        DonGiaDatDeleteFailed = 3104,

        TaiSanNotFound = 3201,
        TaiSanAlreadyExists = 3202,
        TaiSanUpdateFailed = 3203,
        TaiSanDeleteFailed = 3204,

        BanDoNotFound = 4001,
        BanDoAlreadyExists = 4002,
        BanDoUpdateFailed = 4003,
        BanDoDeleteFailed = 4004,
        BanDoDaCongBo = 4005,

        ModelNotPublished = 5001,
        DataFieldNotFound = 5002,
        QueryTimeout = 5003,
        TooManyGroups = 5004,
        InvalidFilter = 5005,
        InvalidQuery = 5006,
        InvalidExpression = 5007,
        InvalidModelDefinition = 5008,
        DashboardLocked = 5009,
        InvalidDashboardLayout = 5010,
        NoPermission = 5011,
        DashboardHidden = 5012,

        UnexpectedError = 9001,
        DatabaseError = 9002,
        FileUploadFailed = 9003,
        FileSizeTooLarge = 9004,
        InvalidFileType = 9005,
        ExternalServiceError = 9006,
    }
}
