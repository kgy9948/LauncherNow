// LauncherNow 부팅 애니메이션 장면 (NowKit/Boot/gen_boot.py 가 만든 파일. 고치려면 거기서)
package com.namulabs.launchernow

internal object BootScene {
    const val LIGHT = 0xFF566079.toInt()
    const val DARK = 0xFF1F2433.toInt()
    const val MS = 980f
    val PARTS = arrayOf(
        "S|M54,31c8,6 12,16 10,30h-20c-2,-14 2,-24 10,-30z|y 60 520 46 0;y 560 640 0 -4;y 640 800 0 4 io",
        "S|M44,54l-7,10h8|y 60 520 46 0;y 560 640 0 -4;y 640 800 0 4 io",
        "S|M64,54l7,10h-8|y 60 520 46 0;y 560 640 0 -4;y 640 800 0 4 io",
        "S|M50,69l4,7l4,-7|y 60 520 46 0;y 560 640 0 -4;y 640 800 0 4 io;p 54 69;sy 60 300 2.4 1.6;sy 520 780 1 0.625 io",
        "F|M49,45a5,5 0 1,0 10,0a5,5 0 1,0 -10,0z|y 60 520 46 0;y 560 640 0 -4;y 640 800 0 4 io;a 420 560 0.3 1;p 54 45;s 640 740 1 1.3;s 740 880 1 0.7692",
        "W|600",
    )
}
