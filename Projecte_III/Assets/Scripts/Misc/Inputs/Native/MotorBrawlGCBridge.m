// Native macOS Apple GameController.framework bridge for MotorBrawl.
// Ensures USB-C and Bluetooth Xbox Series X|S, Xbox One, DualSense, DualShock 4,
// and Switch Pro controllers exposed via macOS DriverKit / GameController.framework
// work reliably inside Unity 2022.3's Input System on Apple Silicon & Intel Macs.
//
// Build universal binary:
//   clang -fobjc-arc -shared -arch arm64 -arch x86_64 \
//     -framework Foundation -framework GameController \
//     -o Projecte_III/Assets/Plugins/macOS/libMotorBrawlGCBridge.dylib \
//     Projecte_III/Assets/scripts/Misc/Inputs/Native/MotorBrawlGCBridge.m

#import <Foundation/Foundation.h>
#import <GameController/GameController.h>
#include <stdint.h>
#include <string.h>

typedef struct {
    int32_t connected;
    float leftX;
    float leftY;
    float rightX;
    float rightY;
    float leftTrigger;
    float rightTrigger;
    uint32_t buttonsMask;
} MBGCState;

// Bit positions in buttonsMask:
// 0: A (South)      1: B (East)       2: X (West)       3: Y (North)
// 4: LeftShoulder   5: RightShoulder  6: Start (Menu)   7: Select (Options)
// 8: DpadUp         9: DpadDown       10: DpadLeft      11: DpadRight
// 12: LeftStickBtn  13: RightStickBtn

static BOOL s_initialized = NO;

void MBGC_Initialize(void) {
    @autoreleasepool {
        if (!s_initialized) {
            s_initialized = YES;
            if (@available(macOS 11.3, *)) {
                GCController.shouldMonitorBackgroundEvents = YES;
            }
            [GCController startWirelessControllerDiscoveryWithCompletionHandler:nil];
        }
    }
}

int32_t MBGC_GetControllerCount(void) {
    @autoreleasepool {
        if (!s_initialized) {
            MBGC_Initialize();
        }
        NSArray<GCController *> *controllers = [GCController controllers];
        int32_t count = 0;
        for (GCController *c in controllers) {
            if (c.extendedGamepad != nil) {
                count++;
            }
        }
        return count;
    }
}

int32_t MBGC_GetControllerName(int32_t index, char *buffer, int32_t bufferSize) {
    @autoreleasepool {
        if (!buffer || bufferSize <= 0) return 0;
        buffer[0] = '\0';
        NSArray<GCController *> *controllers = [GCController controllers];
        int32_t cur = 0;
        for (GCController *c in controllers) {
            if (c.extendedGamepad == nil) continue;
            if (cur == index) {
                NSString *name = c.vendorName ?: c.productCategory ?: @"GameController";
                const char *utf8 = [name UTF8String];
                if (utf8) {
                    strncpy(buffer, utf8, (size_t)(bufferSize - 1));
                    buffer[bufferSize - 1] = '\0';
                    return 1;
                }
                return 0;
            }
            cur++;
        }
        return 0;
    }
}

int32_t MBGC_PollController(int32_t index, MBGCState *outState) {
    @autoreleasepool {
        if (!outState) return 0;
        memset(outState, 0, sizeof(MBGCState));
        if (!s_initialized) {
            MBGC_Initialize();
        }

        NSArray<GCController *> *controllers = [GCController controllers];
        int32_t cur = 0;
        for (GCController *c in controllers) {
            GCExtendedGamepad *gp = c.extendedGamepad;
            if (gp == nil) continue;
            if (cur == index) {
                outState->connected = 1;
                outState->leftX = gp.leftThumbstick.xAxis.value;
                outState->leftY = gp.leftThumbstick.yAxis.value;
                outState->rightX = gp.rightThumbstick.xAxis.value;
                outState->rightY = gp.rightThumbstick.yAxis.value;
                outState->leftTrigger = gp.leftTrigger.value;
                outState->rightTrigger = gp.rightTrigger.value;

                uint32_t mask = 0;
                if (gp.buttonA.isPressed) mask |= (1u << 0);
                if (gp.buttonB.isPressed) mask |= (1u << 1);
                if (gp.buttonX.isPressed) mask |= (1u << 2);
                if (gp.buttonY.isPressed) mask |= (1u << 3);
                if (gp.leftShoulder.isPressed) mask |= (1u << 4);
                if (gp.rightShoulder.isPressed) mask |= (1u << 5);
                if (gp.buttonMenu.isPressed) mask |= (1u << 6);
                if (@available(macOS 10.15, *)) {
                    if (gp.buttonOptions != nil && gp.buttonOptions.isPressed) mask |= (1u << 7);
                }
                if (gp.dpad.up.isPressed) mask |= (1u << 8);
                if (gp.dpad.down.isPressed) mask |= (1u << 9);
                if (gp.dpad.left.isPressed) mask |= (1u << 10);
                if (gp.dpad.right.isPressed) mask |= (1u << 11);
                if (@available(macOS 10.14.1, *)) {
                    if (gp.leftThumbstickButton != nil && gp.leftThumbstickButton.isPressed) mask |= (1u << 12);
                    if (gp.rightThumbstickButton != nil && gp.rightThumbstickButton.isPressed) mask |= (1u << 13);
                }
                outState->buttonsMask = mask;
                return 1;
            }
            cur++;
        }
        return 0;
    }
}
