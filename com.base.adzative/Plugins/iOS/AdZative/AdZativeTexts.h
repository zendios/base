#import <Foundation/Foundation.h>

NS_ASSUME_NONNULL_BEGIN

/// The labels Base draws on a native ad. Same order as the rows in AdZativeTexts.m.
typedef NS_ENUM(NSInteger, AdZativeTextId)
{
    AdZativeTextClose,
    AdZativeTextPod,            // %1$ld of %2$ld
    AdZativeTextNext,
    AdZativeTextContinue,
    AdZativeTextRewardIn,       // %1$ld seconds
    AdZativeTextRewardAlmost,
    AdZativeTextRewardEarned,
};

/// The label in the language of the device (like the ad itself), English when Base has no translation.
FOUNDATION_EXPORT NSString *AdZativeLocalizedText(AdZativeTextId textId);

NS_ASSUME_NONNULL_END
