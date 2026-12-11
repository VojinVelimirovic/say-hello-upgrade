import { useEffect, useRef } from "react";
import { HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import toast from "react-hot-toast";
import { useChat } from "../context/UserContext";
import { useGroup } from "../context/GroupContext";
import { getValidAccessToken } from "../services/authService";

const HUB_URL = `${import.meta.env.VITE_API_URL}/chathub`;

function shorten(text, max = 60) {
  if (!text) return "";
  return text.length > max ? `${text.slice(0, max)}...` : text;
}

function NotificationListener() {
  const { user, userInChat, setRefetchChats } = useChat();
  const { setGroupJoinedOrLeft } = useGroup();
  const openChatRef = useRef(null);

  useEffect(() => {
    openChatRef.current = userInChat;
  }, [userInChat]);

  useEffect(() => {
    if (!user?.userId) return;

    const conn = new HubConnectionBuilder()
      .withUrl(HUB_URL, { accessTokenFactory: getValidAccessToken })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on("NewMessageNotification", (n) => {
      const open = openChatRef.current;
      const isOpen = n.groupId
        ? open?.from === "group" && open?.type?.userId === n.groupId
        : open && open.from !== "group" && open.type?.userId === n.senderId;

      if (!n.groupId) setRefetchChats((prev) => !prev);
      if (n.groupId) setGroupJoinedOrLeft((prev) => !prev);
      if (isOpen) return;

      const text = shorten(n.content);
      toast(n.groupId ? `${n.groupName} - ${n.senderName}: ${text}` : `${n.senderName}: ${text}`);
    });

    conn.on("AddedToGroupNotification", (n) => {
      setGroupJoinedOrLeft((prev) => !prev);
      toast(`You were added to the group "${n.groupName}"`);
    });

    conn.start().catch((err) => console.warn("Notifications connection failed:", err.message));

    return () => {
      conn.stop();
    };
  }, [user?.userId, setRefetchChats, setGroupJoinedOrLeft]);

  return null;
}

export default NotificationListener;