// Bộ chọn ảnh cho iOS (NativeImagePicker.cs): UIImagePickerController thư viện ảnh.
// - Không cần quyền NSPhotoLibraryUsageDescription (bộ chọn chạy ngoài tiến trình app từ iOS 11).
// - Vẽ lại ảnh vào khung mới → "nướng" hướng EXIF (Texture2D.LoadImage của Unity bỏ qua EXIF) + thu nhỏ cạnh dài ≤ maxSize.
// - Ghi JPEG (ảnh có alpha → PNG giữ trong suốt) vào thư mục tạm, trả đường dẫn qua UnitySendMessage (chuỗi rỗng = hủy).
// - iPad bắt buộc trình bày dạng popover; iPhone popover tự thành toàn màn hình.
#import <UIKit/UIKit.h>

extern UIViewController* UnityGetGLViewController(void);
extern "C" void UnitySendMessage(const char* obj, const char* method, const char* msg);

@interface VcctImagePickerDelegate : NSObject <UIImagePickerControllerDelegate, UINavigationControllerDelegate>
@property (nonatomic, copy) NSString* objectName;
@property (nonatomic, copy) NSString* methodName;
@property (nonatomic) int maxSize;
@end

static VcctImagePickerDelegate* s_pickerDelegate = nil;

@implementation VcctImagePickerDelegate

- (void)finish:(NSString*)path
{
    UnitySendMessage([self.objectName UTF8String], [self.methodName UTF8String], path ? [path UTF8String] : "");
    s_pickerDelegate = nil;
}

- (void)imagePickerController:(UIImagePickerController*)picker didFinishPickingMediaWithInfo:(NSDictionary<UIImagePickerControllerInfoKey, id>*)info
{
    UIImage* image = info[UIImagePickerControllerOriginalImage];
    NSString* path = nil;
    if (image != nil)
    {
        CGSize size = image.size;
        CGFloat longest = MAX(size.width, size.height);
        CGFloat scale = (self.maxSize > 0 && longest > self.maxSize) ? self.maxSize / longest : 1.0;
        CGSize target = CGSizeMake(MAX(1.0, floor(size.width * scale)), MAX(1.0, floor(size.height * scale)));
        // Ảnh có kênh alpha (PNG nền trong suốt — vd. nhãn dán) → giữ trong suốt, ghi PNG; ảnh chụp thường → JPEG nhẹ hơn
        CGImageAlphaInfo alpha = CGImageGetAlphaInfo(image.CGImage);
        BOOL hasAlpha = image.CGImage != NULL && alpha != kCGImageAlphaNone && alpha != kCGImageAlphaNoneSkipFirst
                        && alpha != kCGImageAlphaNoneSkipLast;
        UIGraphicsImageRendererFormat* format = [UIGraphicsImageRendererFormat defaultFormat];
        format.scale = 1.0;
        format.opaque = !hasAlpha;
        UIGraphicsImageRenderer* renderer = [[UIGraphicsImageRenderer alloc] initWithSize:target format:format];
        UIImage* output = [renderer imageWithActions:^(UIGraphicsImageRendererContext* ctx) {
            [image drawInRect:CGRectMake(0, 0, target.width, target.height)];
        }];
        NSData* data = hasAlpha ? UIImagePNGRepresentation(output) : UIImageJPEGRepresentation(output, 0.9);
        path = [NSTemporaryDirectory() stringByAppendingPathComponent:hasAlpha ? @"vcct_picked.png" : @"vcct_picked.jpg"];
        if (data == nil || ![data writeToFile:path atomically:YES]) path = nil;
    }
    [picker dismissViewControllerAnimated:YES completion:nil];
    [self finish:path];
}

- (void)imagePickerControllerDidCancel:(UIImagePickerController*)picker
{
    [picker dismissViewControllerAnimated:YES completion:nil];
    [self finish:nil];
}

@end

extern "C" void _VCCT_PickImage(const char* objectName, const char* methodName, int maxSize)
{
    NSString* obj = [NSString stringWithUTF8String:objectName ? objectName : ""];
    NSString* method = [NSString stringWithUTF8String:methodName ? methodName : ""];
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController* root = UnityGetGLViewController();
        if (root == nil || ![UIImagePickerController isSourceTypeAvailable:UIImagePickerControllerSourceTypePhotoLibrary])
        {
            UnitySendMessage([obj UTF8String], [method UTF8String], "");
            return;
        }
        VcctImagePickerDelegate* del = [[VcctImagePickerDelegate alloc] init];
        del.objectName = obj;
        del.methodName = method;
        del.maxSize = maxSize;
        s_pickerDelegate = del;   // giữ tham chiếu (delegate của picker là weak)

        UIImagePickerController* picker = [[UIImagePickerController alloc] init];
        picker.sourceType = UIImagePickerControllerSourceTypePhotoLibrary;
        picker.delegate = del;
        picker.modalPresentationStyle = UIModalPresentationPopover;
        UIPopoverPresentationController* pop = picker.popoverPresentationController;
        if (pop != nil)
        {
            pop.sourceView = root.view;
            pop.sourceRect = CGRectMake(CGRectGetMidX(root.view.bounds), CGRectGetMidY(root.view.bounds), 1, 1);
            pop.permittedArrowDirections = 0;
        }
        [root presentViewController:picker animated:YES completion:nil];
    });
}
