// Lưu ảnh vào app Ảnh (Photos) cho GallerySaver.cs.
// - iOS 14+: chỉ xin quyền “thêm ảnh” (PHAccessLevelAddOnly) — không đọc được ảnh khác của người dùng.
// - Cần NSPhotoLibraryAddUsageDescription trong Info.plist và Photos.framework (IosInfoPlistPostprocessor thêm khi build).
// - Kết quả trả qua UnitySendMessage: "ok" | "denied" | "error".
#import <Foundation/Foundation.h>
#import <Photos/Photos.h>

extern "C" void UnitySendMessage(const char* obj, const char* method, const char* msg);

static void VcctSend(NSString* obj, NSString* method, const char* msg)
{
    UnitySendMessage([obj UTF8String], [method UTF8String], msg);
}

static void VcctWrite(NSURL* url, NSString* obj, NSString* method)
{
    [[PHPhotoLibrary sharedPhotoLibrary] performChanges:^{
        [PHAssetChangeRequest creationRequestForAssetFromImageAtFileURL:url];
    } completionHandler:^(BOOL success, NSError* error) {
        if (!success) NSLog(@"[VcctGallerySaver] %@", error);
        VcctSend(obj, method, success ? "ok" : "error");
    }];
}

extern "C" void _VCCT_SaveToPhotos(const char* path, const char* gameObject, const char* method)
{
    NSURL* url = [NSURL fileURLWithPath:[NSString stringWithUTF8String:path]];
    NSString* obj = [NSString stringWithUTF8String:gameObject];
    NSString* meth = [NSString stringWithUTF8String:method];
    if (![[NSFileManager defaultManager] fileExistsAtPath:url.path]) { VcctSend(obj, meth, "error"); return; }

    void (^handle)(PHAuthorizationStatus) = ^(PHAuthorizationStatus status) {
        BOOL allowed = status == PHAuthorizationStatusAuthorized;
        if (@available(iOS 14, *)) allowed = allowed || status == PHAuthorizationStatusLimited;
        if (allowed) VcctWrite(url, obj, meth);
        else VcctSend(obj, meth, "denied");
    };
    if (@available(iOS 14, *))
        [PHPhotoLibrary requestAuthorizationForAccessLevel:PHAccessLevelAddOnly handler:handle];
    else
        [PHPhotoLibrary requestAuthorization:handle];
}
