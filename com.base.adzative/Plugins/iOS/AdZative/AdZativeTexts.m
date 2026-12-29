#import "AdZativeTexts.h"

// The same texts as zen-android/plugins/src/main/res/values-*/strings.xml.
static NSDictionary<NSString *, NSArray<NSString *> *> *Texts(void)
{
    return @{
        @"en" : @[ @"Close ad", @"Ad %1$ld of %2$ld", @"Next", @"Continue to app", @"Reward in %1$lds", @"Almost there…", @"Reward earned" ],
        @"vi" : @[ @"Đóng quảng cáo", @"Quảng cáo %1$ld/%2$ld", @"Tiếp", @"Vào game", @"Nhận thưởng sau %1$ld giây", @"Sắp xong…", @"Đã nhận thưởng" ],
        @"es" : @[ @"Cerrar anuncio", @"Anuncio %1$ld de %2$ld", @"Siguiente", @"Ir al juego", @"Recompensa en %1$ld s", @"Casi listo…", @"Recompensa obtenida" ],
        @"pt" : @[ @"Fechar anúncio", @"Anúncio %1$ld de %2$ld", @"Próximo", @"Ir para o jogo", @"Recompensa em %1$ld s", @"Quase lá…", @"Recompensa recebida" ],
        @"fr" : @[ @"Fermer la pub", @"Pub %1$ld sur %2$ld", @"Suivant", @"Aller au jeu", @"Récompense dans %1$ld s", @"Presque fini…", @"Récompense obtenue" ],
        @"de" : @[ @"Werbung schließen", @"Werbung %1$ld von %2$ld", @"Weiter", @"Zum Spiel", @"Belohnung in %1$ld s", @"Fast geschafft…", @"Belohnung erhalten" ],
        @"it" : @[ @"Chiudi annuncio", @"Annuncio %1$ld di %2$ld", @"Avanti", @"Vai al gioco", @"Premio tra %1$ld s", @"Ci siamo quasi…", @"Premio ottenuto" ],
        @"ru" : @[ @"Закрыть рекламу", @"Реклама %1$ld из %2$ld", @"Далее", @"Перейти в игру", @"Награда через %1$ld с", @"Почти готово…", @"Награда получена" ],
        @"tr" : @[ @"Reklamı kapat", @"Reklam %1$ld/%2$ld", @"İleri", @"Oyuna geç", @"Ödüle %1$ld sn", @"Az kaldı…", @"Ödül kazanıldı" ],
        @"id" : @[ @"Tutup iklan", @"Iklan %1$ld dari %2$ld", @"Lanjut", @"Masuk ke game", @"Hadiah dalam %1$ld dtk", @"Hampir selesai…", @"Hadiah didapat" ],
        @"ja" : @[ @"広告を閉じる", @"広告 %1$ld/%2$ld", @"次へ", @"ゲームへ", @"報酬まで %1$ld 秒", @"もうすぐです…", @"報酬を獲得しました" ],
        @"ko" : @[ @"광고 닫기", @"광고 %1$ld/%2$ld", @"다음", @"게임으로 이동", @"%1$ld초 후 보상", @"거의 다 됐어요…", @"보상 획득" ],
        @"zh" : @[ @"关闭广告", @"广告 %1$ld/%2$ld", @"下一个", @"进入游戏", @"%1$ld 秒后获得奖励", @"马上就好…", @"已获得奖励" ],
        @"th" : @[ @"ปิดโฆษณา", @"โฆษณา %1$ld/%2$ld", @"ถัดไป", @"เข้าเกม", @"รับรางวัลใน %1$ld วินาที", @"ใกล้เสร็จแล้ว…", @"ได้รับรางวัลแล้ว" ],
        @"pl" : @[ @"Zamknij reklamę", @"Reklama %1$ld z %2$ld", @"Dalej", @"Przejdź do gry", @"Nagroda za %1$ld s", @"Już prawie…", @"Nagroda zdobyta" ],
        @"ms" : @[ @"Tutup iklan", @"Iklan %1$ld daripada %2$ld", @"Seterusnya", @"Ke permainan", @"Ganjaran dalam %1$ld s", @"Hampir siap…", @"Ganjaran diperoleh" ],
        @"hi" : @[ @"विज्ञापन बंद करें", @"विज्ञापन %1$ld/%2$ld", @"आगे", @"गेम पर जाएँ", @"%1$ld सेकंड में इनाम", @"बस हो गया…", @"इनाम मिल गया" ],
        @"zh-Hant" : @[ @"關閉廣告", @"廣告 %1$ld/%2$ld", @"下一個", @"進入遊戲", @"%1$ld 秒後獲得獎勵", @"快好了…", @"已獲得獎勵" ],
    };
}

NSString *AdZativeLocalizedText(AdZativeTextId textId)
{
    static NSArray<NSString *> *row;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        NSDictionary<NSString *, NSArray<NSString *> *> *texts = Texts();
        // "zh-Hant-TW", "zh-TW", "pt-BR", "en-US"
        NSString *code = NSLocale.preferredLanguages.firstObject ?: @"en";
        NSString *language = [code componentsSeparatedByString:@"-"].firstObject;
        BOOL traditional = [code hasPrefix:@"zh-Hant"] || [code hasPrefix:@"zh-TW"] || [code hasPrefix:@"zh-HK"];
        row = (traditional ? texts[@"zh-Hant"] : texts[language]) ?: texts[@"en"];
    });
    return row[textId];
}
