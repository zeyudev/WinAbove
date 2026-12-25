package main

import (
	"archive/zip"
	"bytes"
	"crypto/rand"
	_ "embed"
	"encoding/hex"
	"errors"
	"fmt"
	"io"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
	"syscall"
	"unsafe"
)

//go:embed payload.zip
var payload []byte

const version = "1.1.2"

var (
	user32                   = syscall.NewLazyDLL("user32.dll")
	messageBoxW              = user32.NewProc("MessageBoxW")
	kernel32                 = syscall.NewLazyDLL("kernel32.dll")
	getUserDefaultUILanguage = kernel32.NewProc("GetUserDefaultUILanguage")
)

func main() {
	missingText := "Missing embedded application resources."
	extractText := "Failed to extract the app: "
	startText := "Failed to start the app: "
	if chineseUI() {
		missingText = "缺少内嵌应用资源。"
		extractText = "解压应用失败："
		startText = "启动应用失败："
	}

	if len(payload) == 0 {
		showError(missingText)
		return
	}

	local, err := os.UserHomeDir()
	if err != nil {
		showError(extractText + err.Error())
		return
	}
	appRoot := filepath.Join(local, "AppData", "Local", "WinAbove", "app", version)
	appExe := filepath.Join(appRoot, "WinAbove.exe")
	marker := filepath.Join(appRoot, ".version")

	ready := false
	if data, err := os.ReadFile(marker); err == nil && string(data) == version {
		if _, err := os.Stat(appExe); err == nil {
			ready = true
		}
	}

	if !ready {
		tempRoot := appRoot + ".tmp-" + randomSuffix()
		if err := extractPayload(tempRoot); err != nil {
			_ = os.RemoveAll(tempRoot)
			if _, statErr := os.Stat(appExe); statErr != nil {
				showError(extractText + err.Error())
				return
			}
		} else {
			if err := os.WriteFile(filepath.Join(tempRoot, ".version"), []byte(version), 0644); err != nil {
				_ = os.RemoveAll(tempRoot)
				showError(extractText + err.Error())
				return
			}
			_ = os.RemoveAll(appRoot)
			if err := os.Rename(tempRoot, appRoot); err != nil {
				_ = os.RemoveAll(tempRoot)
				showError(extractText + err.Error())
				return
			}
		}
	}

	cmd := exec.Command(appExe)
	cmd.Dir = appRoot
	if err := cmd.Start(); err != nil {
		showError(startText + err.Error())
	}
}

func chineseUI() bool {
	r, _, _ := getUserDefaultUILanguage.Call()
	return (uint16(r) & 0x7F) == 0x04
}

func extractPayload(dest string) error {
	if err := os.MkdirAll(dest, 0755); err != nil {
		return err
	}

	reader, err := zip.NewReader(bytes.NewReader(payload), int64(len(payload)))
	if err != nil {
		return err
	}

	for _, file := range reader.File {
		name := filepath.Clean(filepath.FromSlash(file.Name))
		if name == "." || name == ".." || strings.HasPrefix(name, ".."+string(filepath.Separator)) || filepath.IsAbs(name) {
			return errors.New("invalid archive entry: " + file.Name)
		}

		target := filepath.Join(dest, name)
		if file.FileInfo().IsDir() {
			if err := os.MkdirAll(target, 0755); err != nil {
				return err
			}
			continue
		}

		if err := os.MkdirAll(filepath.Dir(target), 0755); err != nil {
			return err
		}

		source, err := file.Open()
		if err != nil {
			return err
		}
		out, err := os.OpenFile(target, os.O_CREATE|os.O_TRUNC|os.O_WRONLY, file.Mode())
		if err != nil {
			_ = source.Close()
			return err
		}
		_, copyErr := io.Copy(out, source)
		closeErr := source.Close()
		outCloseErr := out.Close()
		if copyErr != nil {
			return copyErr
		}
		if closeErr != nil {
			return closeErr
		}
		if outCloseErr != nil {
			return outCloseErr
		}
	}

	return nil
}

func randomSuffix() string {
	b := make([]byte, 16)
	if _, err := rand.Read(b); err != nil {
		return fmt.Sprintf("%d", os.Getpid())
	}
	return hex.EncodeToString(b)
}

func showError(message string) {
	ptr, err := syscall.UTF16PtrFromString(message)
	if err != nil {
		return
	}
	caption, _ := syscall.UTF16PtrFromString("WinAbove")
	messageBoxW.Call(0, uintptr(unsafe.Pointer(ptr)), uintptr(unsafe.Pointer(caption)), 0x00000010)
}
